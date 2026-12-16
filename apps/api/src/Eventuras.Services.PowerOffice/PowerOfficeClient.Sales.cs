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
        var products = await SendAsync<List<PowerOfficeProduct>>(HttpMethod.Get,
            $"Products?codes={Uri.EscapeDataString(code)}", cancellationToken: cancellationToken);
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
}
