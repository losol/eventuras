using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.Services.Invoicing;

public interface IInvoicingProvider
{
    bool AcceptPaymentProvider(PaymentMethod.PaymentProvider provider);

    /// <exception cref="InvoicingException">Something gone wrong.</exception>
    /// <returns>New external invoice.</returns>
    Task<InvoiceResult> CreateInvoiceAsync(InvoiceInfo info);

    /// <summary>The payer's customer as invoicing would find it, or null if the provider keeps none.</summary>
    Task<CustomerPreview> PreviewCustomerAsync(InvoiceInfo info) => Task.FromResult<CustomerPreview>(null);

    /// <summary>How invoicing would send the invoice to the customer, or null if it creates a draft.</summary>
    Task<InvoiceDelivery?> GetDirectDeliveryAsync(InvoiceInfo info) => Task.FromResult<InvoiceDelivery?>(null);

    /// <summary>The invoice's payment status in the accounting system, or null if the provider can't tell.</summary>
    /// <exception cref="InvoicingException">The accounting system could not be asked.</exception>
    Task<InvoicePaymentStatus> GetPaymentStatusAsync(Invoice invoice) => Task.FromResult<InvoicePaymentStatus>(null);

    /// <summary>The event's project and products in the accounting system, or null if the provider isn't set up. Writes nothing.</summary>
    /// <exception cref="InvoicingException">The accounting system could not be asked.</exception>
    Task<InvoicingSetup> GetSetupAsync(InvoicingSetupRequest request) => Task.FromResult<InvoicingSetup>(null);

    /// <summary>Creates what <see cref="GetSetupAsync" /> finds missing and returns the setup after; null as there.</summary>
    /// <exception cref="InvoicingException">The accounting system could not be asked.</exception>
    Task<InvoicingSetup> EnsureSetupAsync(InvoicingSetupRequest request) => Task.FromResult<InvoicingSetup>(null);
}
