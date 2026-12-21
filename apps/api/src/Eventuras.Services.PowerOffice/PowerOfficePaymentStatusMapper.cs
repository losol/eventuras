#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Eventuras.Services.Invoicing;
using NodaTime;
using NodaTime.Text;

namespace Eventuras.Services.PowerOffice;

/// <summary>Maps what PowerOffice knows about a sales order and its invoice to a payment status.</summary>
public static class PowerOfficePaymentStatusMapper
{
    /// <param name="invoice">The outgoing invoice with the sales order's id, if one is sent.</param>
    /// <param name="sentState">The sales order's sent state, null if PowerOffice has no sales order with the id.</param>
    /// <param name="matchedEntries">The ledger entries in the invoice's match, when <see cref="NeedsMatch" />.</param>
    /// <param name="matchUnreadable">The match was needed but the customer ledger could not be read.</param>
    public static InvoicePaymentStatus Map(PowerOfficeOutgoingInvoice? invoice, PowerOfficeSentState? sentState,
        IReadOnlyCollection<PowerOfficeLedgerEntry>? matchedEntries = null, bool matchUnreadable = false)
    {
        if (invoice != null)
        {
            return FromInvoice(invoice, matchedEntries, matchUnreadable);
        }

        if (sentState == null)
        {
            return Unknown("PowerOffice has no sales order or invoice with this id. It may have been deleted.");
        }

        if (!string.IsNullOrWhiteSpace(sentState.LastErrorMessage))
        {
            return Unknown($"Sending the invoice from PowerOffice failed: {sentState.LastErrorMessage}");
        }

        // Replica lag right after sending; the next refresh finds the invoice.
        if (sentState.SentDateTimeOffset != null && sentState.IsInvoiceBeingProcessed != true)
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Unknown, InvoiceNo(sentState.InvoiceNo),
                Message: "The invoice is sent, but PowerOffice has no balance for it yet. Try again shortly.");
        }

        return new InvoicePaymentStatus(InvoicePaymentState.NotSent);
    }

    /// <summary>Settled invoices in a match need its entries to tell a payment from a credit note or write-off.</summary>
    public static bool NeedsMatch(PowerOfficeOutgoingInvoice invoice) =>
        IsInvoice(invoice) && invoice.IsReversed != true && invoice.Balance <= 0 && invoice.MatchId != null;

    private static bool IsInvoice(PowerOfficeOutgoingInvoice invoice) =>
        invoice.VoucherType == null ||
        string.Equals(invoice.VoucherType, "OutgoingInvoice", StringComparison.OrdinalIgnoreCase);

    private static InvoicePaymentStatus FromInvoice(PowerOfficeOutgoingInvoice invoice,
        IReadOnlyCollection<PowerOfficeLedgerEntry>? matchedEntries, bool matchUnreadable)
    {
        var number = InvoiceNo(invoice.InvoiceNo);
        var dueDate = ParseDate(invoice.DueDate);

        if (!IsInvoice(invoice))
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Unknown, number, DueDate: dueDate,
                Message: $"PowerOffice reports this as {invoice.VoucherType}, not an invoice.");
        }

        if (invoice.IsReversed == true)
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Reversed, number, DueDate: dueDate);
        }

        switch (invoice.Balance)
        {
            case null:
                return new InvoicePaymentStatus(InvoicePaymentState.Unknown, number, DueDate: dueDate,
                    Message: "PowerOffice reports no balance for the invoice.");
            case > 0:
                return new InvoicePaymentStatus(InvoicePaymentState.Unpaid, number, invoice.Balance, dueDate);
        }

        if (invoice.MatchId != null && matchedEntries == null && matchUnreadable)
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Settled, number, invoice.Balance, dueDate);
        }

        // Settled without a match can't be told apart from a payment, so it counts as paid.
        if (invoice.MatchId == null || matchedEntries == null)
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Paid, number, invoice.Balance, dueDate);
        }

        var (state, message) = Settlement(invoice, matchedEntries);
        return new InvoicePaymentStatus(state, number, invoice.Balance, dueDate, message);
    }

    // A payment wins, also when the invoice is partly credited or written off.
    private static (InvoicePaymentState State, string? Message) Settlement(PowerOfficeOutgoingInvoice invoice,
        IReadOnlyCollection<PowerOfficeLedgerEntry> entries)
    {
        var others = entries.Where(e => e.VoucherId == null || e.VoucherId != invoice.Id).ToList();
        var credited = others.Any(e => e.IsWriteOff != true && Is(e, "OutgoingCreditNote"));
        var writtenOff = others.Any(e => e.IsWriteOff == true);
        var reversed = others.Any(e => e.IsWriteOff != true && Is(e, "ReversalVoucher"));
        var paid = others.Any(e => e.IsWriteOff != true && e.Amount < 0 && !Is(e, "OutgoingCreditNote")
                                   && !Is(e, "ReversalVoucher") && !Is(e, "OutgoingInvoice"));

        return (paid, credited, writtenOff, reversed) switch
        {
            (true, _, _, _) => (InvoicePaymentState.Paid, null),
            (false, true, false, false) => (InvoicePaymentState.Credited, null),
            (false, false, true, false) => (InvoicePaymentState.WrittenOff, null),
            (false, false, false, true) => (InvoicePaymentState.Reversed, null),
            (false, false, false, false) => (InvoicePaymentState.Unknown,
                "The invoice is settled in PowerOffice, but its match has no payment, credit note or write-off."),
            _ => (InvoicePaymentState.Unknown,
                "The invoice is settled in PowerOffice by a mix of credit notes, write-offs or reversals.")
        };
    }

    private static bool Is(PowerOfficeLedgerEntry entry, string voucherType) =>
        string.Equals(entry.VoucherType, voucherType, StringComparison.OrdinalIgnoreCase);

    private static InvoicePaymentStatus Unknown(string message) =>
        new(InvoicePaymentState.Unknown, Message: message);

    private static string? InvoiceNo(long? number) => number?.ToString(CultureInfo.InvariantCulture);

    private static LocalDate? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var parsed = LocalDatePattern.Iso.Parse(value.Length > 10 ? value[..10] : value);
        return parsed.Success ? parsed.Value : null;
    }
}
