#nullable enable

using System.Collections.Generic;
using Eventuras.Domain;

namespace Eventuras.Services.Invoicing;

public enum InvoiceFeedbackSeverity
{
    Info,
    Warning
}

/// <summary>Something the person invoicing should know about an invoice that was created.</summary>
/// <param name="Code">Stable, dotted code clients can switch on, e.g. <c>customer.delivery.fallback</c>.</param>
public sealed record InvoiceFeedback(string Code, InvoiceFeedbackSeverity Severity, string Message);

public static class InvoiceFeedbackCodes
{
    /// <summary>The customer can't receive the requested delivery (e.g. EHF), so another one is used.</summary>
    public const string DeliveryFallback = "customer.delivery.fallback";

    /// <summary>The customer was updated, but the note saying so could not be added.</summary>
    public const string ChangeNoteFailed = "customer.change-note.failed";

    /// <summary>The event's project could not be created, so the invoice has no project.</summary>
    public const string ProjectCreateFailed = "project.create.failed";
}

/// <summary>A created invoice and the feedback from the accounting system.</summary>
public sealed record InvoiceCreated(Invoice Invoice, IReadOnlyList<InvoiceFeedback> Feedback);
