#nullable enable
using System;
using System.Globalization;
using Eventuras.Services.Invoicing;
using NodaTime;
using NodaTime.Text;

namespace Eventuras.Services.PowerOffice;

/// <summary>Maps what PowerOffice knows about a sales order and its invoice to a payment status.</summary>
public static class PowerOfficePaymentStatusMapper
{
    /// <param name="invoice">The outgoing invoice with the sales order's id, if one is sent.</param>
    /// <param name="sentState">The sales order's sent state, null if PowerOffice has no sales order with the id.</param>
    public static InvoicePaymentStatus Map(PowerOfficeOutgoingInvoice? invoice, PowerOfficeSentState? sentState)
    {
        if (invoice != null)
        {
            return FromInvoice(invoice);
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

    private static InvoicePaymentStatus FromInvoice(PowerOfficeOutgoingInvoice invoice)
    {
        var number = InvoiceNo(invoice.InvoiceNo);
        var dueDate = ParseDate(invoice.DueDate);

        if (!string.Equals(invoice.VoucherType, "OutgoingInvoice", StringComparison.OrdinalIgnoreCase)
            && invoice.VoucherType != null)
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Unknown, number, DueDate: dueDate,
                Message: $"PowerOffice reports this as {invoice.VoucherType}, not an invoice.");
        }

        if (invoice.IsReversed == true)
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Unknown, number, DueDate: dueDate,
                Message: "The invoice is reversed in PowerOffice.");
        }

        return invoice.Balance switch
        {
            null => new InvoicePaymentStatus(InvoicePaymentState.Unknown, number, DueDate: dueDate,
                Message: "PowerOffice reports no balance for the invoice."),
            > 0 => new InvoicePaymentStatus(InvoicePaymentState.Unpaid, number, invoice.Balance, dueDate),
            // A negative balance is an overpayment.
            _ => new InvoicePaymentStatus(InvoicePaymentState.Paid, number, invoice.Balance, dueDate)
        };
    }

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
