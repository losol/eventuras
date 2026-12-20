#nullable enable

using System.Linq;
using Eventuras.Services.Invoicing;

namespace Eventuras.WebApi.Controllers.v3.Events;

/// <summary>What the event's invoices need in the accounting system, and whether it is there.</summary>
public class EventInvoicingSetupDto
{
    public EventInvoicingSetupDto(EventInvoicingSetup setup)
    {
        Configured = setup.Provider != null;
        Provider = setup.Provider;
        Ready = setup.Ready;
        Project = setup.Project == null ? null : new InvoicingSetupProjectDto(setup.Project);
        Products = setup.Products.Select(p => new InvoicingSetupProductDto(p)).ToArray();
    }

    /// <summary>False when the organization has no accounting system set up; project is then null and products empty.</summary>
    public bool Configured { get; set; }

    /// <summary>The accounting system, e.g. PowerOffice.</summary>
    public string? Provider { get; set; }

    /// <summary>Nothing is missing. A disabled or unavailable project doesn't count as missing.</summary>
    public bool Ready { get; set; }

    public InvoicingSetupProjectDto? Project { get; set; }

    public InvoicingSetupProductDto[] Products { get; set; }
}

public class InvoicingSetupProjectDto
{
    public InvoicingSetupProjectDto(ProjectSetup project)
    {
        State = project.State;
        Code = project.Code;
        Name = project.Name;
        Message = project.Message;
    }

    public ProjectSetupState State { get; set; }

    /// <summary>The project code the invoices get; for <c>Disabled</c>, the code set on the event, if any.</summary>
    public string? Code { get; set; }

    public string? Name { get; set; }

    /// <summary>Why the project is <c>Unavailable</c>.</summary>
    public string? Message { get; set; }
}

public class InvoicingSetupProductDto
{
    public InvoicingSetupProductDto(EventProductSetup product)
    {
        ProductId = product.ProductId;
        ProductVariantId = product.ProductVariantId;
        Code = product.Code;
        Name = product.Name;
        Price = product.Price;
        VatPercent = product.VatPercent;
        SalesAccount = product.SalesAccount;
        State = product.State;
        Message = product.Message;
    }

    public int ProductId { get; set; }
    public int? ProductVariantId { get; set; }

    /// <summary>The product code on invoice lines.</summary>
    public string Code { get; set; }

    public string Name { get; set; }

    /// <summary>Unit price excluding VAT.</summary>
    public decimal Price { get; set; }

    public int VatPercent { get; set; }

    /// <summary>The existing product's sales account, or the one a new product gets.</summary>
    public int? SalesAccount { get; set; }

    public ProductSetupState State { get; set; }

    /// <summary>Why a missing product could not be created.</summary>
    public string? Message { get; set; }
}
