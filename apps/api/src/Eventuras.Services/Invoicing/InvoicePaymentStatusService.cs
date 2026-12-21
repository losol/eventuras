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
using Eventuras.Services.Events;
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
    private readonly IEventInfoAccessControlService _eventInfoAccessControlService;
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
        IEventInfoAccessControlService eventInfoAccessControlService,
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
        _eventInfoAccessControlService = eventInfoAccessControlService ??
                                         throw new ArgumentNullException(nameof(eventInfoAccessControlService));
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

        return await RefreshInvoiceAsync(invoice, organization, cancellationToken);
    }

    public async Task<EventInvoicePaymentRefresh> RefreshEventAsync(int eventId,
        CancellationToken cancellationToken = default)
    {
        var eventInfo = await _db.EventInfos
                            .Include(e => e.Organization)
                            .FirstOrDefaultAsync(e => e.EventInfoId == eventId, cancellationToken)
                        ?? throw new NotFoundException($"Event {eventId} not found.");

        var user = _httpContextAccessor.HttpContext?.User;
        if (user == null || user.IsAnonymous())
        {
            throw new NotAccessibleException("Anonymous users cannot check invoices.");
        }

        await _eventInfoAccessControlService.CheckEventManageAccessAsync(eventInfo, cancellationToken);
        await CheckSelectedOrganizationAsync(eventInfo.Organization, cancellationToken);

        var invoices = await _db.Invoices
            .Include(i => i.Orders)
            .ThenInclude(o => o.Registration)
            .ThenInclude(r => r.EventInfo)
            .Where(i => i.ExternalInvoiceId != null && i.ExternalInvoiceId.Trim() != "" &&
                        i.Orders.Any(o => o.Registration.EventInfoId == eventId))
            .OrderBy(i => i.InvoiceId)
            .ToListAsync(cancellationToken);

        var results = new List<InvoicePaymentRefreshResult>(invoices.Count);
        foreach (var invoice in invoices)
        {
            try
            {
                // Orders of other organizations are outside this admin's access.
                if (invoice.Orders.Any(o => o.Registration.EventInfo.OrganizationId != eventInfo.OrganizationId))
                {
                    throw new InvoicingException("The invoice has orders from another organization.");
                }

                var refresh = await RefreshInvoiceAsync(invoice, eventInfo.Organization, cancellationToken);
                results.Add(new InvoicePaymentRefreshResult(invoice.InvoiceId, invoice.Paid, refresh, null));
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not DbUpdateException)
            {
                _logger.LogWarning(ex, "Payment status refresh failed for invoice {InvoiceId} of event {EventId}",
                    invoice.InvoiceId, eventId);
                results.Add(new InvoicePaymentRefreshResult(invoice.InvoiceId, invoice.Paid, null, ex.Message));
            }
        }

        return new EventInvoicePaymentRefresh(results, SystemClock.Instance.GetCurrentInstant());
    }

    private async Task<InvoicePaymentRefresh> RefreshInvoiceAsync(Invoice invoice, Organization organization,
        CancellationToken cancellationToken)
    {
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
        [InvoicePaymentState.Settled] = "settled",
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

        // Settled may be a credit note or write-off as well as a payment, so it leaves the flag as it is.
        var paid = status.State == InvoicePaymentState.Settled
            ? invoice.Paid
            : status.State == InvoicePaymentState.Paid;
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
            InvoicePaymentState.Settled => $"{number} has nothing outstanding in the accounting system",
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
