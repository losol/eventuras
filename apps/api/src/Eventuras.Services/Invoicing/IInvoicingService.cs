using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.Services.Invoicing;

public interface IInvoicingService
{
    /// <summary>
    ///     Creates new invoice from the given order array.
    ///     Allows to explicitly specify invoice information via the <c>info</c> param.
    ///     If no info is specified, it will be generated from the given <c>orders</c> automatically.
    /// </summary>
    /// <param name="orders">Array of orders (not empty).</param>
    /// <param name="info">Optional explicitly specified invoice info.</param>
    /// <exception cref="InvoicingException">Failed to create invoice.</exception>
    /// <exception cref="Exceptions.InvalidOperationServiceException">The orders can't be invoiced.</exception>
    Task<InvoiceCreated> CreateInvoiceAsync(Order[] orders, InvoiceInfo info = null);

    /// <summary>
    ///     What invoicing these orders would do to the payer's customer in the accounting system,
    ///     and whether the invoice would be sent to the customer directly. Writes nothing.
    /// </summary>
    /// <exception cref="InvoicingException">Failed to look up the customer.</exception>
    /// <exception cref="Exceptions.InvalidOperationServiceException">The orders can't be invoiced.</exception>
    Task<InvoicePreview> PreviewAsync(Order[] orders, InvoiceInfo info = null);

    /// <summary>
    ///     Gets invoice by its id.
    /// </summary>
    /// <param name="invoiceId">Invoice id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="Exceptions.NotFoundException">No invoice with that id.</exception>
    /// <returns>Invoice with the given id.</returns>
    Task<Invoice> GetInvoiceByIdAsync(int invoiceId, CancellationToken cancellationToken = default);
}

/// <param name="Customer">The payer's customer; null when the provider keeps no customers.</param>
/// <param name="DirectDelivery">How the invoice would be sent to the customer; null when it becomes a draft.</param>
public sealed record InvoicePreview(CustomerPreview Customer, InvoiceDelivery? DirectDelivery);
