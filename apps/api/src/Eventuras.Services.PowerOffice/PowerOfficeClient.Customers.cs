#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.PowerOffice;

public partial class PowerOfficeClient
{
    /// <summary>Customers with this organization number, filtered by PowerOffice.</summary>
    public Task<List<PowerOfficeCustomer>> GetCustomersByOrganizationNumberAsync(string organizationNumber,
        CancellationToken cancellationToken = default) =>
        SendAsync<List<PowerOfficeCustomer>>(HttpMethod.Get,
            $"Customers?organizationNumbers={Uri.EscapeDataString(organizationNumber)}",
            cancellationToken: cancellationToken);

    /// <summary>Customers with this email address, filtered by PowerOffice.</summary>
    public Task<List<PowerOfficeCustomer>> GetCustomersByEmailAsync(string email,
        CancellationToken cancellationToken = default) =>
        SendAsync<List<PowerOfficeCustomer>>(HttpMethod.Get,
            $"Customers?emailAddresses={Uri.EscapeDataString(email)}",
            cancellationToken: cancellationToken);

    public Task<List<PowerOfficeCustomer>> GetCustomersByNumberAsync(long number,
        CancellationToken cancellationToken = default) =>
        SendAsync<List<PowerOfficeCustomer>>(HttpMethod.Get,
            $"Customers?customerNos={number.ToString(CultureInfo.InvariantCulture)}",
            cancellationToken: cancellationToken);

    public Task<PowerOfficeCustomer> CreateCustomerAsync(PowerOfficeCustomer customer,
        CancellationToken cancellationToken = default) =>
        SendAsync<PowerOfficeCustomer>(HttpMethod.Post, "Customers", customer,
            cancellationToken: cancellationToken);

    public Task<PowerOfficeCustomer> PatchCustomerAsync(long id, IReadOnlyList<PowerOfficePatchOperation> operations,
        CancellationToken cancellationToken = default) =>
        SendAsync<PowerOfficeCustomer>(HttpMethod.Patch,
            $"Customers/{id.ToString(CultureInfo.InvariantCulture)}", operations, "application/json-patch+json",
            cancellationToken);
}
