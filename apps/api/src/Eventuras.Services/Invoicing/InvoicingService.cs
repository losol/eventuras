using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.Auth;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.Exceptions;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Invoicing.Projects;
using Eventuras.Services.Orders;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Eventuras.Services.Invoicing;

internal class InvoicingService : IInvoicingService
{
    private readonly IBusinessEventService _businessEventService;
    private readonly IInvoicingProvider[] _components;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<InvoicingService> _logger;
    private readonly IOrderAccessControlService _orderAccessControlService;
    private readonly IRegistrationRetrievalService _registrationRetrievalService;

    public InvoicingService(
        IEnumerable<IInvoicingProvider> components,
        IOrderAccessControlService orderAccessControlService,
        IBusinessEventService businessEventService,
        IRegistrationRetrievalService registrationRetrievalService,
        IHttpContextAccessor httpContextAccessor,
        ILogger<InvoicingService> logger,
        ApplicationDbContext db)
    {
        _components = components?.ToArray() ?? throw new ArgumentNullException(nameof(components));
        _orderAccessControlService = orderAccessControlService ??
                                     throw new ArgumentNullException(nameof(orderAccessControlService));
        _businessEventService = businessEventService ?? throw new ArgumentNullException(nameof(businessEventService));
        _registrationRetrievalService = registrationRetrievalService ?? throw new ArgumentNullException(nameof(registrationRetrievalService));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<InvoiceCreated> CreateInvoiceAsync(Order[] orders, InvoiceInfo info)
    {
        ArgumentNullException.ThrowIfNull(orders);
        foreach (var order in orders)
        {
            await _orderAccessControlService.CheckOrderUpdateAccessAsync(order);
        }

        orders.Check();

        info ??= InvoiceInfo.CreateFromOrderList(orders);

        _logger.LogInformation("Making invoice for orders: {OrderIds}, payment method: {PaymentMethod}",
            info.OrderId,
            info.PaymentMethod);

        var invoice = new Invoice { Orders = orders.ToList() };

        var provider = _components.FirstOrDefault(c => c
            .AcceptPaymentProvider(info.PaymentMethod));

        CustomerSyncResult customerSync = null;
        ProjectSyncResult project = null;
        IReadOnlyList<InvoiceFeedback> feedback = [];
        if (provider == null)
        {
            _logger.LogWarning("No invoicing provider found for payment method {PaymentMethod}", info.PaymentMethod);
        }
        else
        {
            var result = await provider.CreateInvoiceAsync(info);
            invoice.ExternalInvoiceId = result.InvoiceId;
            customerSync = result.CustomerSync;
            project = result.Project;
            feedback = result.Feedback;
        }

        // All orders in a single invoice share the same tenant. Derive from
        // the first order's registration → event → organization (header-independent).
        var organizationUuid = orders.Length > 0
            ? await _registrationRetrievalService.GetOrganizationUuidAsync(orders[0].RegistrationId)
            : null;

        var actorUserUuid = _httpContextAccessor.HttpContext?.User?.GetUserId();

        AssignProject(orders, info.Event, project, organizationUuid, actorUserUuid);

        foreach (var order in orders)
        {
            order.Invoice = invoice;
            order.Status = Order.OrderStatus.Invoiced;
            _businessEventService.AddEvent(
                BusinessEventSubjects.ForOrder(order.Uuid),
                "order.status.changed",
                $"Status changed to {Order.OrderStatus.Invoiced} (invoiced)",
                organizationUuid: organizationUuid,
                actorUserUuid: actorUserUuid);
            AddCustomerSyncEvents(order, customerSync, organizationUuid, actorUserUuid);
            foreach (var item in feedback)
            {
                AddFeedbackEvent(order, item, organizationUuid, actorUserUuid);
            }

            _db.Orders.Update(order);
        }

        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync();
        return new InvoiceCreated(invoice, feedback);
    }

    // The detail stays in the system log; warnings carry the correlation id to find it there.
    private void AddFeedbackEvent(Order order, InvoiceFeedback item, Guid? organizationUuid, Guid? actorUserUuid)
    {
        var correlationId = item.Severity == InvoiceFeedbackSeverity.Warning
            ? _httpContextAccessor.HttpContext?.TraceIdentifier
            : null;
        var message = correlationId == null ? item.Message : $"{item.Message} Reference: {correlationId}";
        _businessEventService.AddEvent(BusinessEventSubjects.ForOrder(order.Uuid), EventType(item), message,
            organizationUuid: organizationUuid, actorUserUuid: actorUserUuid,
            metadata: correlationId == null ? null : new { correlationId });
    }

    private static string EventType(InvoiceFeedback item) =>
        item.Code.StartsWith("invoice.", StringComparison.Ordinal) ? item.Code : $"invoice.{item.Code}";

    public async Task<InvoicePreview> PreviewAsync(Order[] orders, InvoiceInfo info = null)
    {
        ArgumentNullException.ThrowIfNull(orders);
        foreach (var order in orders)
        {
            await _orderAccessControlService.CheckOrderUpdateAccessAsync(order);
        }

        orders.Check();

        info ??= InvoiceInfo.CreateFromOrderList(orders);
        var provider = _components.FirstOrDefault(c => c.AcceptPaymentProvider(info.PaymentMethod));
        return provider == null
            ? new InvoicePreview(null, null)
            : new InvoicePreview(await provider.PreviewCustomerAsync(info), await provider.GetDirectDeliveryAsync(info));
    }

    // Saves the code back so later invoices reuse it; a code set meanwhile is kept.
    private void AssignProject(Order[] orders, InvoiceEvent invoiceEvent, ProjectSyncResult project,
        Guid? organizationUuid, Guid? actorUserUuid)
    {
        if (project == null || invoiceEvent == null)
        {
            return;
        }

        var eventInfo = orders.Select(o => o.Registration.EventInfo)
            .FirstOrDefault(e => e.EventInfoId == invoiceEvent.Id);
        if (eventInfo == null || !string.IsNullOrWhiteSpace(eventInfo.ProjectCode))
        {
            return;
        }

        var code = project.Project.Code;
        eventInfo.ProjectCode = code;
        _businessEventService.AddEvent(BusinessEventSubjects.ForEvent(eventInfo.Uuid),
            project.Created ? "invoice.project.created" : "invoice.project.linked",
            project.Created
                ? $"Project {code} created in the accounting system"
                : $"Project {code} in the accounting system linked to the event",
            organizationUuid: organizationUuid, actorUserUuid: actorUserUuid,
            metadata: new { projectCode = code });
    }

    // Field names only: the audit log keeps no personal data.
    private void AddCustomerSyncEvents(
        Order order, CustomerSyncResult sync, Guid? organizationUuid, Guid? actorUserUuid)
    {
        if (sync == null)
        {
            return;
        }

        var subject = BusinessEventSubjects.ForOrder(order.Uuid);
        if (sync.Created)
        {
            _businessEventService.AddEvent(subject, "invoice.customer.created",
                "Customer created in the accounting system",
                organizationUuid: organizationUuid, actorUserUuid: actorUserUuid);
        }

        var updated = sync.Changes.Where(c => c.Applied).Select(c => c.Field).ToList();
        if (updated.Count > 0)
        {
            _businessEventService.AddEvent(subject, "invoice.customer.updated",
                $"Customer updated in the accounting system: {Describe(updated)}",
                organizationUuid: organizationUuid, actorUserUuid: actorUserUuid,
                metadata: new { fields = updated.Select(f => f.ToString()) });
        }

        var kept = sync.Changes.Where(c => !c.Applied).Select(c => c.Field).ToList();
        if (kept.Count > 0)
        {
            _businessEventService.AddEvent(subject, "invoice.customer.mismatch",
                $"Customer in the accounting system differs from the payer, not updated: {Describe(kept)}",
                organizationUuid: organizationUuid, actorUserUuid: actorUserUuid,
                metadata: new { fields = kept.Select(f => f.ToString()) });
        }
    }

    private static string Describe(IEnumerable<CustomerField> fields) =>
        string.Join(", ", fields.Select(f => f.ToString().ToLowerInvariant()));

    public async Task<Invoice> GetInvoiceByIdAsync(int invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Orders)
            .FirstOrDefaultAsync(i => i.InvoiceId == invoiceId);

        if (invoice == null)
        {
            throw new NotFoundException($"Invoice {invoiceId} not found.");
        }

        foreach (var order in invoice.Orders)
        {
            await _orderAccessControlService.CheckOrderReadAccessAsync(order);
        }

        return invoice;
    }
}
