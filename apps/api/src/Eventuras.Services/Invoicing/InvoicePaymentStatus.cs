#nullable enable

using System.Collections.Generic;
using NodaTime;

namespace Eventuras.Services.Invoicing;

public enum InvoicePaymentState
{
    /// <summary>The invoice draft has not been turned into an invoice yet.</summary>
    NotSent,

    /// <summary>The invoice is sent and has an outstanding balance.</summary>
    Unpaid,

    /// <summary>The invoice is sent and nothing is outstanding.</summary>
    Paid,

    /// <summary>Settled by credit notes, not by a payment.</summary>
    Credited,

    /// <summary>Settled by writing it off as a loss, not by a payment.</summary>
    WrittenOff,

    /// <summary>Nothing outstanding, but how it was settled (payment, credit note or write-off) is not known.</summary>
    Settled,

    /// <summary>The invoice voucher is reversed, so the invoice is void.</summary>
    Reversed,

    /// <summary>The accounting system answered, but not with a state Eventuras understands.</summary>
    Unknown
}

/// <summary>An invoice's payment status as the accounting system reports it.</summary>
/// <param name="InvoiceNo">The invoice number in the accounting system, once sent.</param>
/// <param name="OutstandingAmount">What remains to be paid, in the accounting system's currency.</param>
/// <param name="Message">Why the state is <see cref="InvoicePaymentState.Unknown" />, for the admin.</param>
public sealed record InvoicePaymentStatus(
    InvoicePaymentState State,
    string? InvoiceNo = null,
    decimal? OutstandingAmount = null,
    LocalDate? DueDate = null,
    string? Message = null);

/// <summary>The status found, and whether <c>Invoice.Paid</c> changed because of it.</summary>
public sealed record InvoicePaymentRefresh(InvoicePaymentStatus Status, bool Paid, bool Changed, Instant CheckedAt);

/// <summary>One invoice's refresh in an event-wide refresh: the refresh, or the error that stopped it.</summary>
/// <param name="Paid">The invoice's paid flag in Eventuras after the check.</param>
public sealed record InvoicePaymentRefreshResult(int InvoiceId, bool Paid, InvoicePaymentRefresh? Refresh, string? Error);

/// <summary>The refreshes of every sent invoice of an event, in invoice id order.</summary>
public sealed record EventInvoicePaymentRefresh(IReadOnlyList<InvoicePaymentRefreshResult> Invoices, Instant CheckedAt);
