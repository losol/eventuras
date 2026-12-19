#nullable enable
using System;
using System.Collections.Generic;

namespace Eventuras.Services.PowerOffice;

/// <summary>The fields Eventuras sets on a v2 product (<c>ProductDto</c>/<c>ProductPostDto</c>).</summary>
public sealed class PowerOfficeProduct
{
    public long? Id { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public decimal? UnitPrice { get; set; }

    /// <summary>The account number (kontokode) sales of the product are posted to.</summary>
    public long? StandardSalesAccount { get; set; }

    public bool? IsArchived { get; set; }
}

public enum PowerOfficeOrderStatus
{
    Draft,
    Confirmed
}

public enum PowerOfficeLineType
{
    Normal,
    Text,
    Summary,
    InvoiceFee,
    TotalHours
}

/// <summary>A v2 sales order with its lines (<c>SalesOrderCompletePostDto</c>), the invoice draft in Go.</summary>
public sealed class PowerOfficeSalesOrder
{
    public Guid? Id { get; set; }
    public long? SalesOrderNo { get; set; }
    public long? CustomerNo { get; set; }

    /// <summary>The order date as yyyy-MM-dd.</summary>
    public string? SalesOrderDate { get; set; }

    public string? ContractNo { get; set; }
    public string? CustomerReference { get; set; }
    public string? ProjectCode { get; set; }
    public PowerOfficeOrderStatus? SalesOrderStatus { get; set; }
    public List<PowerOfficeSalesOrderLine>? SalesOrderLines { get; set; }
}

/// <summary>Delivery for a send request (<c>SendInvoiceDeliveryType</c>); EHF has no fallback.</summary>
public enum PowerOfficeSendDeliveryType
{
    PdfByEmail,
    PdfPrintForDownload,
    Auto,
    EHF,
    Efaktura,
    AvtaleGiro
}

/// <summary>A v2 send request for a sales order (<c>SendInvoiceRequestPostDto</c>).</summary>
public sealed class PowerOfficeSendInvoiceRequest
{
    public PowerOfficeSendDeliveryType? DeliveryType { get; set; }

    /// <summary>For email delivery; the customer's invoice email when not set.</summary>
    public string? EmailAddress { get; set; }
}

public sealed class PowerOfficeSalesOrderLine
{
    public PowerOfficeLineType LineType { get; set; }
    public int SortOrder { get; set; }
    public string? Description { get; set; }
    public string? ProductCode { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? ProductUnitPrice { get; set; }
}
