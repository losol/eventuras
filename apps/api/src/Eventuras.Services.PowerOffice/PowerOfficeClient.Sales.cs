using System.Text.Json;
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.PowerOffice;

public partial class PowerOfficeClient
{
    /// <summary>The product with this code, archived or not, or null if there is none.</summary>
    public async Task<PowerOfficeProduct?> FindProductByCodeAsync(string code,
        CancellationToken cancellationToken = default)
    {
        var products = await GetListAsync<PowerOfficeProduct>(
            $"Products?codes={Uri.EscapeDataString(code)}", cancellationToken);
        return products.FirstOrDefault(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    public Task<PowerOfficeProduct> CreateProductAsync(PowerOfficeProduct product,
        CancellationToken cancellationToken = default) =>
        SendAsync<PowerOfficeProduct>(HttpMethod.Post, "Products", product, cancellationToken: cancellationToken);

    /// <summary>Creates a sales order with its lines in one call.</summary>
    public Task<PowerOfficeSalesOrder> CreateSalesOrderAsync(PowerOfficeSalesOrder order,
        CancellationToken cancellationToken = default) =>
        SendAsync<PowerOfficeSalesOrder>(HttpMethod.Post, "SalesOrders/Complete", order,
            cancellationToken: cancellationToken);

    /// <summary>Queues the sales order to be invoiced and delivered; the outcome shows in its sent state.</summary>
    public Task<PowerOfficeSendInvoiceRequest> CreateAndSendInvoiceAsync(Guid salesOrderId,
        PowerOfficeSendInvoiceRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PowerOfficeSendInvoiceRequest>(HttpMethod.Post, $"SalesOrders/{salesOrderId}/CreateAndSendInvoice",
            request, cancellationToken: cancellationToken);

    public Task AddSalesOrderNoteAsync(Guid salesOrderId, string text,
        CancellationToken cancellationToken = default) =>
        SendAsync<JsonElement>(HttpMethod.Post, $"SalesOrders/{salesOrderId}/Notes", new { NoteText = text },
            cancellationToken: cancellationToken);
}
