#nullable enable

using Eventuras.Services.Invoicing;
using NodaTime;

namespace Eventuras.WebApi.Controllers.v3.Invoices;

/// <summary>An invoice's payment status, as the accounting system reported it at <see cref="CheckedAt" />.</summary>
public class InvoicePaymentStatusDto
{
    public InvoicePaymentStatusDto(InvoicePaymentRefresh refresh)
    {
        Status = refresh.Status.State;
        Paid = refresh.Paid;
        OutstandingAmount = refresh.Status.OutstandingAmount;
        DueDate = refresh.Status.DueDate;
        InvoiceNo = refresh.Status.InvoiceNo;
        Message = refresh.Status.Message;
        CheckedAt = refresh.CheckedAt;
    }

    public InvoicePaymentState Status { get; set; }

    /// <summary>The invoice's paid flag in Eventuras after the check.</summary>
    public bool Paid { get; set; }

    /// <summary>What remains to be paid, once the invoice is sent.</summary>
    public decimal? OutstandingAmount { get; set; }

    public LocalDate? DueDate { get; set; }

    /// <summary>The invoice number in the accounting system, once sent.</summary>
    public string? InvoiceNo { get; set; }

    /// <summary>Why the status is <c>Unknown</c>.</summary>
    public string? Message { get; set; }

    public Instant CheckedAt { get; set; }
}
