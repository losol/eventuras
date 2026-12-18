#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Infrastructure;
using Eventuras.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.Services.Registrations;

/// <summary>
///     The payment methods a registration or order may use: the event organization's own,
///     or the global ones for an organization that has none (older data).
/// </summary>
internal static class RegistrationPaymentMethods
{
    private sealed record Option(PaymentProvider Provider, bool Active, bool AdminOnly, bool IsDefault);

    /// <summary>The default method, else the first active one anyone may pick; null if none is set up.</summary>
    public static async Task<PaymentProvider?> GetDefaultAsync(
        ApplicationDbContext db,
        Guid? organizationUuid,
        CancellationToken cancellationToken)
    {
        var options = await LoadAsync(db, organizationUuid, cancellationToken);
        var method = options.FirstOrDefault(m => m.IsDefault && m.Active)
                     ?? options.FirstOrDefault(m => m.Active && !m.AdminOnly);
        return method?.Provider;
    }

    /// <exception cref="InputException">The method is not active, or is admin-only and the caller isn't an admin.</exception>
    public static async Task CheckSelectableAsync(
        ApplicationDbContext db,
        Guid? organizationUuid,
        PaymentProvider provider,
        Func<Task<bool>> isAdmin,
        CancellationToken cancellationToken)
    {
        var options = await LoadAsync(db, organizationUuid, cancellationToken);
        if (options.Count == 0)
        {
            // Nothing set up anywhere: keep the old behaviour and accept any provider.
            return;
        }

        var method = options.FirstOrDefault(m => m.Provider == provider);
        if (method is not { Active: true })
        {
            throw new InputException($"Payment method {provider} is not available for this event.");
        }

        if (method.AdminOnly && !await isAdmin())
        {
            throw new InputException($"Payment method {provider} can only be chosen by an admin.");
        }
    }

    private static async Task<List<Option>> LoadAsync(
        ApplicationDbContext db,
        Guid? organizationUuid,
        CancellationToken cancellationToken)
    {
        if (organizationUuid is { } orgUuid)
        {
            var own = await db.OrganizationPaymentMethods
                .AsNoTracking()
                .Where(m => m.OrganizationUuid == orgUuid)
                .OrderBy(m => m.Provider)
                .Select(m => new Option(m.Provider, m.Active, m.AdminOnly, m.IsDefault))
                .ToListAsync(cancellationToken);

            if (own.Count > 0)
            {
                return own;
            }
        }

        return await db.PaymentMethods
            .AsNoTracking()
            .OrderBy(m => m.Provider)
            .Select(m => new Option(m.Provider, m.Active, m.AdminOnly, m.IsDefault))
            .ToListAsync(cancellationToken);
    }
}
