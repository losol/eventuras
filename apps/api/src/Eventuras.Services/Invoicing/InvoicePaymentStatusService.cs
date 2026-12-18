#nullable enable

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
using Eventuras.Services.Organizations;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NodaTime;

namespace Eventuras.Services.Invoicing;

internal class InvoicePaymentStatusService : IInvoicePaymentStatusService
{
    private readonly IBusinessEventService _businessEventService;
    private readonly ICurrentOrganizationAccessorService _currentOrganizationAccessorService;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<InvoicePaymentStatusService> _logger;
    private readonly IInvoicingProvider[] _providers;
    private readonly IRegistrationAccessControlService _registrationAccessControlService;

    public InvoicePaymentStatusService(
        IEnumerable<IInvoicingProvider> providers,
        IRegistrationAccessControlService registrationAccessControlService,
        ICurrentOrganizationAccessorService currentOrganizationAccessorService,
        IBusinessEventService businessEventService,
        IHttpContextAccessor httpContextAccessor,
        ILogger<InvoicePaymentStatusService> logger,
        ApplicationDbContext db)
    {
        _providers = providers?.ToArray() ?? throw new ArgumentNullException(nameof(providers));
        _registrationAccessControlService = registrationAccessControlService ??
                                            throw new ArgumentNullException(nameof(registrationAccessControlService));
        _currentOrganizationAccessorService = currentOrganizationAccessorService ??
                                              throw new ArgumentNullException(
                                                  nameof(currentOrganizationAccessorService));
        _businessEventService = businessEventService ?? throw new ArgumentNullException(nameof(businessEventService));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<InvoicePaymentRefresh> RefreshAsync(int invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await _db.Invoices
                          .Include(i => i.Orders)
                          .ThenInclude(o => o.Registration)
                          .ThenInclude(r => r.EventInfo)
                          .ThenInclude(e => e.Organization)
                          .FirstOrDefaultAsync(i => i.InvoiceId == invoiceId, cancellationToken)
                      ?? throw new NotFoundException($"Invoice {invoiceId} not found.");

        await CheckAccessAsync(invoice, cancellationToken);

        if (invoice.Orders.Count == 0)
        {
            throw new InvoicingException("The invoice has no orders, so its payment method is unknown.");
        }

        var organization = invoice.Orders[0].Registration.EventInfo.Organization;
        await CheckSelectedOrganizationAsync(organization, cancellationToken);

        if (string.IsNullOrWhiteSpace(invoice.ExternalInvoiceId))
        {
            throw new InvoicingException("The invoice was not sent to an accounting system.");
        }

        var paymentMethod = invoice.Orders[0].PaymentMethod;
        var provider = _providers.FirstOrDefault(p => p.AcceptPaymentProvider(paymentMethod))
                       ?? throw new InvoicingException(
                           $"No accounting system handles invoices paid by {paymentMethod}.");
        var status = await provider.GetPaymentStatusAsync(invoice)
                     ?? throw new InvoicingException(
                         $"The accounting system for {paymentMethod} does not report payment status.");

        var changed = await ApplyAsync(invoice, status, organization.Uuid, cancellationToken);
        if (changed)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("Invoice {InvoiceId} payment status {State}, paid {Paid}, changed {Changed}",
            invoice.InvoiceId, status.State, invoice.Paid, changed);
        return new InvoicePaymentRefresh(status, invoice.Paid, changed, SystemClock.Instance.GetCurrentInstant());
    }

    private const string EventPrefix = "invoice.payment.";

    // Settled states and their event names; NotSent and Unknown say nothing about payment.
    private static readonly Dictionary<InvoicePaymentState, string> SettledStates = new()
    {
        [InvoicePaymentState.Unpaid] = "unpaid",
        [InvoicePaymentState.Paid] = "paid",
        [InvoicePaymentState.Credited] = "credited",
        [InvoicePaymentState.WrittenOff] = "writtenoff",
        [InvoicePaymentState.Reversed] = "reversed"
    };

    // Only Paid sets Paid; credited, written off and reversed invoices were not paid. An event is
    // recorded when the state differs from the last recorded one, or from Paid when none is.
    private async Task<bool> ApplyAsync(Invoice invoice, InvoicePaymentStatus status, Guid organizationUuid,
        CancellationToken cancellationToken)
    {
        if (!SettledStates.TryGetValue(status.State, out var name))
        {
            return false;
        }

        var paid = status.State == InvoicePaymentState.Paid;
        var flagChanged = invoice.Paid != paid;
        var previous = await LastRecordedStateAsync(invoice.Orders[0], cancellationToken)
                       ?? SettledStates[invoice.Paid ? InvoicePaymentState.Paid : InvoicePaymentState.Unpaid];
        invoice.Paid = paid;
        if (previous == name)
        {
            return flagChanged;
        }

        var actorUserUuid = _httpContextAccessor.HttpContext?.User?.GetUserId();
        var number = status.InvoiceNo == null ? "Invoice" : $"Invoice {status.InvoiceNo}";
        var message = status.State switch
        {
            InvoicePaymentState.Paid => $"{number} is paid in the accounting system",
            InvoicePaymentState.Credited => $"{number} is credited in the accounting system",
            InvoicePaymentState.WrittenOff => $"{number} is written off in the accounting system",
            InvoicePaymentState.Reversed => $"{number} is reversed in the accounting system",
            _ => $"{number} has an outstanding balance in the accounting system"
        };
        foreach (var order in invoice.Orders)
        {
            _businessEventService.AddEvent(BusinessEventSubjects.ForOrder(order.Uuid), EventPrefix + name, message,
                organizationUuid: organizationUuid, actorUserUuid: actorUserUuid,
                metadata: new { invoiceNo = status.InvoiceNo });
        }

        return true;
    }

    private async Task<string?> LastRecordedStateAsync(Order order, CancellationToken cancellationToken)
    {
        var subject = BusinessEventSubjects.ForOrder(order.Uuid);
        var eventType = await _db.BusinessEvents.AsNoTracking()
            .Where(e => e.SubjectType == subject.Type && e.SubjectUuid == subject.Uuid &&
                        e.EventType.StartsWith(EventPrefix))
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Uuid)
            .Select(e => e.EventType)
            .FirstOrDefaultAsync(cancellationToken);
        return eventType?[EventPrefix.Length..];
    }

    private async Task CheckAccessAsync(Invoice invoice, CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user == null || user.IsAnonymous())
        {
            throw new NotAccessibleException("Anonymous users cannot check invoices.");
        }

        if (invoice.Orders.Count == 0 && !user.IsSystemAdmin())
        {
            throw new NotAccessibleException($"Invoice {invoice.InvoiceId} has no orders.");
        }

        foreach (var order in invoice.Orders)
        {
            if (!await _registrationAccessControlService.HasAdminAccessAsync(order.Registration, cancellationToken))
            {
                throw new NotAccessibleException($"Not an admin of the organization of invoice {invoice.InvoiceId}.");
            }
        }
    }

    // Providers read their keys from the selected organization's settings.
    private async Task CheckSelectedOrganizationAsync(Organization organization, CancellationToken cancellationToken)
    {
        var selected = await _currentOrganizationAccessorService.GetCurrentOrganizationAsync(
            cancellationToken: cancellationToken);
        if (selected?.OrganizationId != organization.OrganizationId)
        {
            throw new InvoicingException(
                $"Select the invoice's organization, {organization.Name} (id {organization.OrganizationId}), " +
                "to check its payment status.");
        }
    }
}
