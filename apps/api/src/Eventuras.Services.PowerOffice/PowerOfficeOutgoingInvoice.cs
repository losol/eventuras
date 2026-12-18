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

    /// <summary>The customer ledger match the invoice is in, typically with its payments or credit notes.</summary>
    public long? MatchId { get; set; }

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

/// <summary>The fields Eventuras reads from a v2 customer ledger entry (<c>CustomerLedgerEntryDto</c>).</summary>
public sealed class PowerOfficeLedgerEntry
{
    public long? Id { get; set; }

    /// <summary>Posted amount in the client currency; a payment has the opposite sign of the invoice.</summary>
    public decimal? Amount { get; set; }

    /// <summary>The voucher's id; an invoice's entry has the invoice's id.</summary>
    public Guid? VoucherId { get; set; }

    /// <summary>A v2 <c>VoucherType</c> such as <c>OutgoingCreditNote</c> or <c>IncomingOcrGiro</c>.</summary>
    public string? VoucherType { get; set; }

    /// <summary>Made by Go's write-off function: not a payment.</summary>
    public bool? IsWriteOff { get; set; }
}
