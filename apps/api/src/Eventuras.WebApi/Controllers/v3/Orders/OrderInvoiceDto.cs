#nullable enable

using System;
using Eventuras.Domain;

namespace Eventuras.WebApi.Controllers.v3.Orders;

/// <summary>The invoice an order is on.</summary>
public class OrderInvoiceDto
{
    [Obsolete("For JSON deserialization only, do not use manually", true)]
    public OrderInvoiceDto() { }

    public OrderInvoiceDto(Invoice invoice)
    {
        InvoiceId = invoice.InvoiceId;
        Uuid = invoice.Uuid;
        ExternalInvoiceId = invoice.ExternalInvoiceId;
        Paid = invoice.Paid;
    }

    public int InvoiceId { get; set; }

    public Guid Uuid { get; set; }

    /// <summary>Id in the accounting system. For PowerOffice, the sales order id (not its number).</summary>
    public string? ExternalInvoiceId { get; set; }

    public bool Paid { get; set; }
}
