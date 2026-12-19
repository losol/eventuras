using System.Collections.Generic;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Invoicing.Projects;

namespace Eventuras.Services.Invoicing;

public class InvoiceResult
{
    public InvoiceResult()
    {
    }

    public InvoiceResult(string invoiceId) => InvoiceId = invoiceId;
    public string InvoiceId { get; set; }

    public List<string> LogEntries { get; } = new();

    /// <summary>What the person invoicing should know, such as a delivery fallback.</summary>
    public List<InvoiceFeedback> Feedback { get; } = new();

    /// <summary>The payer's customer in the accounting system, when the provider keeps one.</summary>
    public CustomerSyncResult CustomerSync { get; set; }

    /// <summary>The project the provider found or created for an event without a project code.</summary>
    public ProjectSyncResult Project { get; set; }

    /// <summary>How the invoice was sent or queued to the customer; null when it was left as a draft.</summary>
    public InvoiceDelivery? SentBy { get; set; }
}
