#nullable enable

using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.WebApi.Controllers.v3.Invoices;

public class InvoiceRequestDto
{
    public int[] OrderIds { get; set; } = null!;

    /// <summary>
    ///     Customer fields to overwrite in the accounting system with the payer's details.
    ///     Empty fields there are always filled in. Leave out to use the default rules.
    /// </summary>
    public CustomerField[]? CustomerFieldsToUpdate { get; set; }
}
