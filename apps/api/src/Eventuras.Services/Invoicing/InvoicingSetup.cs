#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace Eventuras.Services.Invoicing;

public enum ProjectSetupState
{
    /// <summary>The organization doesn't create projects for events.</summary>
    Disabled,
    Exists,
    Missing,

    /// <summary>The accounting system could not be asked, e.g. for lack of permission.</summary>
    Unavailable
}

public enum ProductSetupState
{
    Exists,
    Missing
}

/// <summary>What an event's invoices need in the accounting system.</summary>
/// <param name="ProjectCode">The project code set on the event, if any.</param>
/// <param name="Products">One product line per code the event's invoices can use.</param>
public sealed record InvoicingSetupRequest(
    InvoiceEvent Event,
    string? ProjectCode,
    IReadOnlyList<InvoiceLine> Products);

/// <param name="Message">A short reason for <see cref="ProjectSetupState.Unavailable" />, safe to show.</param>
/// <param name="Created">Created by this call.</param>
public sealed record ProjectSetup(
    ProjectSetupState State,
    string? Code,
    string? Name,
    string? Message = null,
    bool Created = false);

/// <param name="SalesAccount">The existing product's account, or the one a new product gets.</param>
/// <param name="Message">Why a missing product could not be created, safe to show.</param>
/// <param name="Created">Created by this call.</param>
public sealed record ProductSetup(
    string Code,
    int? SalesAccount,
    ProductSetupState State,
    string? Message = null,
    bool Created = false);

/// <summary>The event's project and products as the accounting system has them.</summary>
/// <param name="Provider">The accounting system's name, e.g. PowerOffice.</param>
public sealed record InvoicingSetup(string Provider, ProjectSetup Project, IReadOnlyList<ProductSetup> Products);

/// <summary>An event product or variant as its invoice lines would carry it, and its state in the accounting system.</summary>
public sealed record EventProductSetup(
    int ProductId,
    int? ProductVariantId,
    string Code,
    string Name,
    decimal Price,
    int VatPercent,
    int? SalesAccount,
    ProductSetupState State,
    string? Message);

/// <summary>An event's accounting setup; <see cref="Provider" /> is null when no accounting system is set up.</summary>
public sealed record EventInvoicingSetup(
    string? Provider,
    ProjectSetup? Project,
    IReadOnlyList<EventProductSetup> Products)
{
    public static readonly EventInvoicingSetup NotConfigured = new(null, null, []);

    /// <summary>Nothing is missing: a disabled or unavailable project doesn't block invoicing.</summary>
    public bool Ready => Project?.State != ProjectSetupState.Missing &&
                         Products.All(p => p.State == ProductSetupState.Exists);
}
