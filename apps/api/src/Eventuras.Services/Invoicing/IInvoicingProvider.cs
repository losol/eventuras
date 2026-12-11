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
}
