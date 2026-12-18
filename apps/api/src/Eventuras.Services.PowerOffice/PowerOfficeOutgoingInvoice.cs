#nullable enable
using System;

namespace Eventuras.Services.PowerOffice;

/// <summary>The fields Eventuras reads from a v2 outgoing invoice (<c>OutgoingInvoiceDto</c>).</summary>
public sealed class PowerOfficeOutgoingInvoice
{
    /// <summary>The same id as the sales order it was sent from.</summary>
    public Guid? Id { get; set; }

    public long? InvoiceNo { get; set; }
    public long? OrderNo { get; set; }

    /// <summary>What remains to be paid, in the client currency. Zero shows as paid in Go.</summary>
    public decimal? Balance { get; set; }

    public decimal? TotalAmount { get; set; }

    /// <summary>The due date as yyyy-MM-dd.</summary>
    public string? DueDate { get; set; }

    public bool? IsReversed { get; set; }

    /// <summary><c>OutgoingInvoice</c> or <c>OutgoingCreditNote</c>; a string so new values don't break reads.</summary>
    public string? VoucherType { get; set; }
}

/// <summary>Whether a sales order has been sent as an invoice (<c>InvoiceSentStateDto</c>).</summary>
public sealed class PowerOfficeSentState
{
    public Guid? Id { get; set; }
    public long? InvoiceNo { get; set; }
    public bool? IsInvoiceBeingProcessed { get; set; }
    public string? LastErrorMessage { get; set; }
    public DateTimeOffset? SentDateTimeOffset { get; set; }
}
