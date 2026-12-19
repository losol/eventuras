#nullable enable

using System.Linq;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.WebApi.Controllers.v3.Invoices;

/// <summary>The payer's customer in the accounting system, as invoicing would find it.</summary>
public class InvoicePreviewDto
{
    public InvoicePreviewDto(InvoicePreview invoice)
    {
        var preview = invoice.Customer;
        Delivery = invoice.DirectDelivery;
        SendsDirectly = invoice.DirectDelivery != null;
        SupportsCustomers = preview != null;
        CustomerExists = preview?.Exists ?? false;
        Fields = preview?.Changes.Select(c => new CustomerFieldDifferenceDto(c)).ToArray() ?? [];
    }

    /// <summary>False when the payment method's accounting system keeps no customers.</summary>
    public bool SupportsCustomers { get; set; }

    /// <summary>False when invoicing creates a new customer.</summary>
    public bool CustomerExists { get; set; }

    /// <summary>Fields where the accounting system differs from the payer.</summary>
    public CustomerFieldDifferenceDto[] Fields { get; set; }

    /// <summary>True when invoicing sends the invoice to the customer; false when it creates a draft to approve.</summary>
    public bool SendsDirectly { get; set; }

    /// <summary>How the invoice is sent to the customer, Email or Ehf; null when it becomes a draft.</summary>
    public InvoiceDelivery? Delivery { get; set; }
}

public class CustomerFieldDifferenceDto(CustomerFieldChange change)
{
    public CustomerField Field { get; set; } = change.Field;

    /// <summary>The value in the accounting system.</summary>
    public string? AccountingValue { get; set; } = change.Current;

    /// <summary>The payer's value in Eventuras.</summary>
    public string? EventurasValue { get; set; } = change.Wanted;

    /// <summary>Whether the default rules would overwrite it, or the field is empty in the accounting system.</summary>
    public bool UpdatedByDefault { get; set; } = change.Applied;
}
