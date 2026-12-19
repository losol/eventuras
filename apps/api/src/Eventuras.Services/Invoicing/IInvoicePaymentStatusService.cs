#nullable enable

using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.Invoicing;

public interface IInvoicePaymentStatusService
{
    /// <summary>
    ///     Asks the accounting system for the invoice's payment status and updates <c>Invoice.Paid</c> to match.
    ///     For admins of the invoice's organization, with that organization selected, and system admins.
    /// </summary>
    /// <exception cref="Exceptions.NotFoundException">No invoice with the id.</exception>
    /// <exception cref="Exceptions.NotAccessibleException">Not an admin of the invoice's organization.</exception>
    /// <exception cref="InvoicingException">The status could not be checked.</exception>
    Task<InvoicePaymentRefresh> RefreshAsync(int invoiceId, CancellationToken cancellationToken = default);
}
