#nullable enable

using System.Collections.Generic;
using System.Linq;
using Eventuras.Domain;
using Eventuras.Services.Invoicing;

namespace Eventuras.WebApi.Controllers.v3.Invoices;

public class InvoiceDto
{
    public InvoiceDto(Invoice invoice, IReadOnlyList<InvoiceFeedback>? feedback = null)
    {
        Feedback = feedback?.Select(f => new InvoiceFeedbackDto(f.Code, f.Severity,
            f.Detail == null ? f.Message : $"{f.Message} {f.Detail}")).ToArray() ?? [];
        InvoiceId = invoice.InvoiceId;
        ExternalInvoiceId = invoice.ExternalInvoiceId;
        Paid = invoice.Paid;
        OrderIds = invoice.Orders.Select(o => o.OrderId).ToArray();
    }

    public int InvoiceId { get; set; }

    public string ExternalInvoiceId { get; set; }

    public bool Paid { get; set; }

    public int[] OrderIds { get; set; }

    /// <summary>What the accounting system reported when the invoice was created, such as a delivery fallback.</summary>
    public InvoiceFeedbackDto[] Feedback { get; set; }
}

/// <param name="Code">Stable code to switch on, e.g. <c>customer.delivery.fallback</c>.</param>
public sealed record InvoiceFeedbackDto(string Code, InvoiceFeedbackSeverity Severity, string Message);
