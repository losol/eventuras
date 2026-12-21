#nullable enable

using System.Linq;
using Eventuras.Services.Invoicing;
using NodaTime;

namespace Eventuras.WebApi.Controllers.v3.Invoices;

/// <summary>The payment status refresh of every sent invoice of an event, with counts per outcome.</summary>
public class EventInvoicePaymentStatusDto
{
    public EventInvoicePaymentStatusDto(EventInvoicePaymentRefresh refresh)
    {
        Invoices = refresh.Invoices.Select(i => new EventInvoicePaymentStatusItemDto(i)).ToArray();
        Checked = Invoices.Length;
        Changed = Invoices.Count(i => i.Changed);
        Failed = Invoices.Count(i => i.Error != null);
        Paid = Count(InvoicePaymentState.Paid);
        Unpaid = Count(InvoicePaymentState.Unpaid);
        Credited = Count(InvoicePaymentState.Credited);
        WrittenOff = Count(InvoicePaymentState.WrittenOff);
        Settled = Count(InvoicePaymentState.Settled);
        Reversed = Count(InvoicePaymentState.Reversed);
        NotSent = Count(InvoicePaymentState.NotSent);
        Unknown = Count(InvoicePaymentState.Unknown);
        CheckedAt = refresh.CheckedAt;
    }

    private int Count(InvoicePaymentState state) => Invoices.Count(i => i.Status == state);

    /// <summary>Invoices checked, failed ones included.</summary>
    public int Checked { get; set; }

    /// <summary>Invoices whose paid flag or recorded payment state changed.</summary>
    public int Changed { get; set; }

    public int Paid { get; set; }
    public int Unpaid { get; set; }
    public int Credited { get; set; }
    public int WrittenOff { get; set; }

    /// <summary>Invoices with nothing outstanding where it is not known whether they were paid, credited or written off.</summary>
    public int Settled { get; set; }

    public int Reversed { get; set; }
    public int NotSent { get; set; }
    public int Unknown { get; set; }

    /// <summary>Invoices that could not be checked; see each invoice's error.</summary>
    public int Failed { get; set; }

    public Instant CheckedAt { get; set; }

    public EventInvoicePaymentStatusItemDto[] Invoices { get; set; }
}

public class EventInvoicePaymentStatusItemDto
{
    public EventInvoicePaymentStatusItemDto(InvoicePaymentRefreshResult result)
    {
        InvoiceId = result.InvoiceId;
        InvoiceNo = result.Refresh?.Status.InvoiceNo;
        Status = result.Refresh?.Status.State;
        Paid = result.Paid;
        Changed = result.Refresh?.Changed ?? false;
        Message = result.Refresh?.Status.Message;
        Error = result.Error;
    }

    public int InvoiceId { get; set; }

    /// <summary>The invoice number in the accounting system, once sent.</summary>
    public string? InvoiceNo { get; set; }

    /// <summary>The status found; null when the check failed.</summary>
    public InvoicePaymentState? Status { get; set; }

    /// <summary>The invoice's paid flag in Eventuras after the check.</summary>
    public bool Paid { get; set; }

    public bool Changed { get; set; }

    /// <summary>Why the status is <c>Unknown</c>.</summary>
    public string? Message { get; set; }

    /// <summary>Why the check failed.</summary>
    public string? Error { get; set; }
}
