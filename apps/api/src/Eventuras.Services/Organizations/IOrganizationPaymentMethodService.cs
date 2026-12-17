using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;

namespace Eventuras.Services.Organizations;

/// <summary>The payment methods one organization offers.</summary>
public interface IOrganizationPaymentMethodService
{
    /// <exception cref="Exceptions.NotAccessibleException">Not an admin of the organization.</exception>
    Task<IReadOnlyList<OrganizationPaymentMethod>> ListAsync(
        Organization organization,
        CancellationToken cancellationToken = default);

    /// <summary>Making a method the default unsets the previous default.</summary>
    /// <exception cref="Exceptions.NotFoundException">The organization doesn't have the method.</exception>
    /// <exception cref="Exceptions.InputException">The default isn't active.</exception>
    /// <exception cref="Exceptions.NotAccessibleException">Not an admin of the organization.</exception>
    Task<OrganizationPaymentMethod> UpdateAsync(
        Organization organization,
        PaymentMethod.PaymentProvider provider,
        OrganizationPaymentMethodUpdate update,
        CancellationToken cancellationToken = default);
}

public sealed record OrganizationPaymentMethodUpdate(bool Active, bool AdminOnly, bool IsDefault);
