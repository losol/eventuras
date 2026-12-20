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
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Eventuras.Services.Invoicing;

internal class InvoicingSetupService : IInvoicingSetupService
{
    private readonly IBusinessEventService _businessEventService;
    private readonly ICurrentOrganizationAccessorService _currentOrganizationAccessorService;
    private readonly ApplicationDbContext _db;
    private readonly IEventInfoAccessControlService _eventInfoAccessControlService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<InvoicingSetupService> _logger;
    private readonly IInvoicingProvider[] _providers;

    public InvoicingSetupService(
        IEnumerable<IInvoicingProvider> providers,
        IEventInfoAccessControlService eventInfoAccessControlService,
        ICurrentOrganizationAccessorService currentOrganizationAccessorService,
        IBusinessEventService businessEventService,
        IHttpContextAccessor httpContextAccessor,
        ILogger<InvoicingSetupService> logger,
        ApplicationDbContext db)
    {
        _providers = providers?.ToArray() ?? throw new ArgumentNullException(nameof(providers));
        _eventInfoAccessControlService = eventInfoAccessControlService ??
                                         throw new ArgumentNullException(nameof(eventInfoAccessControlService));
        _currentOrganizationAccessorService = currentOrganizationAccessorService ??
                                              throw new ArgumentNullException(
                                                  nameof(currentOrganizationAccessorService));
        _businessEventService = businessEventService ?? throw new ArgumentNullException(nameof(businessEventService));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<EventInvoicingSetup> GetAsync(int eventId, CancellationToken cancellationToken = default)
    {
        var (eventInfo, products) = await LoadAsync(eventId, cancellationToken);
        var request = Request(eventInfo, products);
        foreach (var provider in _providers)
        {
            var setup = await provider.GetSetupAsync(request);
            if (setup != null)
            {
                return Combine(setup, products);
            }
        }

        return EventInvoicingSetup.NotConfigured;
    }

    public async Task<EventInvoicingSetup> EnsureAsync(int eventId, CancellationToken cancellationToken = default)
    {
        var (eventInfo, products) = await LoadAsync(eventId, cancellationToken);
        var request = Request(eventInfo, products);
        foreach (var provider in _providers)
        {
            var setup = await provider.EnsureSetupAsync(request);
            if (setup != null)
            {
                Record(eventInfo, setup);
                await _db.SaveChangesAsync(cancellationToken);
                return Combine(setup, products);
            }
        }

        return EventInvoicingSetup.NotConfigured;
    }

    private async Task<(EventInfo, List<(Product, ProductVariant?)>)> LoadAsync(int eventId,
        CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user == null || user.IsAnonymous())
        {
            throw new NotAccessibleException("Anonymous users cannot set up invoicing.");
        }

        var eventInfo = await _db.EventInfos
                            .Include(e => e.Organization)
                            .Include(e => e.Products)
                            .ThenInclude(p => p.ProductVariants)
                            .FirstOrDefaultAsync(e => e.EventInfoId == eventId, cancellationToken)
                        ?? throw new NotFoundException($"Event {eventId} not found.");

        await _eventInfoAccessControlService.CheckEventManageAccessAsync(eventInfo, cancellationToken);

        // Providers read their keys from the selected organization's settings.
        var selected = await _currentOrganizationAccessorService.GetCurrentOrganizationAsync(
            cancellationToken: cancellationToken);
        if (selected?.OrganizationId != eventInfo.OrganizationId)
        {
            throw new InvoicingException(
                $"Select the event's organization, {eventInfo.Organization.Name} " +
                $"(id {eventInfo.OrganizationId}), to set up invoicing.");
        }

        // A product with variants is ordered by variant, so each variant is its own product in accounting.
        var products = (eventInfo.Products ?? [])
            .Where(p => !p.Archived)
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.ProductId)
            .SelectMany(p =>
            {
                var variants = (p.ProductVariants ?? []).Where(v => !v.Archived)
                    .OrderBy(v => v.ProductVariantId).ToList();
                return variants.Count == 0
                    ? [(p, (ProductVariant?)null)]
                    : variants.Select(v => (p, (ProductVariant?)v));
            })
            .ToList();
        return (eventInfo, products);
    }

    private static InvoicingSetupRequest Request(EventInfo eventInfo,
        IEnumerable<(Product Product, ProductVariant? Variant)> products) =>
        new(new InvoiceEvent(eventInfo.EventInfoId, eventInfo.Title, eventInfo.DateStart),
            eventInfo.ProjectCode,
            products.Select(p => InvoiceLine.ForProduct(p.Product, p.Variant)).ToList());

    private static EventInvoicingSetup Combine(InvoicingSetup setup,
        IEnumerable<(Product Product, ProductVariant? Variant)> products)
    {
        var byCode = setup.Products.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);
        return new EventInvoicingSetup(setup.Provider, setup.Project, products.Select(p =>
        {
            var line = InvoiceLine.ForProduct(p.Product, p.Variant);
            var found = byCode.GetValueOrDefault(line.ProductCode);
            return new EventProductSetup(p.Product.ProductId, p.Variant?.ProductVariantId, line.ProductCode,
                line.Description, line.Price ?? 0, p.Variant?.VatPercent ?? p.Product.VatPercent,
                found?.SalesAccount ?? line.SalesAccount, found?.State ?? ProductSetupState.Missing, found?.Message);
        }).ToList());
    }

    // The provider's own errors stay in the system log; failures carry the correlation id to find them.
    private void Record(EventInfo eventInfo, InvoicingSetup setup)
    {
        var subject = BusinessEventSubjects.ForEvent(eventInfo.Uuid);
        var organizationUuid = eventInfo.Organization.Uuid;
        var actorUserUuid = _httpContextAccessor.HttpContext?.User?.GetUserId();
        var correlationId = _httpContextAccessor.HttpContext?.TraceIdentifier;

        void Add(string type, string message, object metadata) =>
            _businessEventService.AddEvent(subject, type, message, organizationUuid: organizationUuid,
                actorUserUuid: actorUserUuid, metadata: metadata);

        var project = setup.Project;
        if (project.State == ProjectSetupState.Exists && string.IsNullOrWhiteSpace(eventInfo.ProjectCode))
        {
            eventInfo.ProjectCode = project.Code;
            Add(project.Created ? "invoicing.setup.project.created" : "invoicing.setup.project.linked",
                project.Created
                    ? $"Project {project.Code} created in the accounting system"
                    : $"Project {project.Code} in the accounting system linked to the event",
                new { projectCode = project.Code });
        }
        else if (project.State == ProjectSetupState.Exists && project.Created)
        {
            Add("invoicing.setup.project.created", $"Project {project.Code} created in the accounting system",
                new { projectCode = project.Code });
        }
        else if (project.State == ProjectSetupState.Unavailable)
        {
            Add("invoicing.setup.project.failed",
                $"Project {project.Code} could not be set up in the accounting system. Reference: {correlationId}",
                new { projectCode = project.Code, correlationId });
        }

        foreach (var product in setup.Products)
        {
            if (product.Created)
            {
                Add("invoicing.setup.product.created", $"Product {product.Code} created in the accounting system",
                    new { productCode = product.Code, salesAccount = product.SalesAccount });
            }
            else if (product.State == ProductSetupState.Missing)
            {
                Add("invoicing.setup.product.failed",
                    $"Product {product.Code} could not be created in the accounting system. Reference: {correlationId}",
                    new { productCode = product.Code, correlationId });
            }
        }

        _logger.LogInformation("Invoicing setup for event {EventId} with {Provider}: project {ProjectState}, " +
                               "{Created} products created, {Missing} missing",
            eventInfo.EventInfoId, setup.Provider, project.State,
            setup.Products.Count(p => p.Created), setup.Products.Count(p => p.State == ProductSetupState.Missing));
    }
}
