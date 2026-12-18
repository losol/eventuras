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
    /// <summary>The active methods someone may pick; admin-only ones only for an admin.</summary>
    public static async Task<IReadOnlyList<PaymentMethodOption>> ListSelectableAsync(
        ApplicationDbContext db,
        Guid? organizationUuid,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var options = await LoadAsync(db, organizationUuid, cancellationToken);
        return options.Where(m => m.Active && (isAdmin || !m.AdminOnly)).ToList();
    }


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

    private static async Task<List<PaymentMethodOption>> LoadAsync(
        ApplicationDbContext db,
        Guid? organizationUuid,
        CancellationToken cancellationToken)
    {
        var globals = await db.PaymentMethods
            .AsNoTracking()
            .OrderBy(m => m.Provider)
            .ToListAsync(cancellationToken);

        if (organizationUuid is { } orgUuid)
        {
            // Names and types live on the global row, looked up apart so a missing one drops nothing.
            var byProvider = globals.ToDictionary(g => g.Provider);
            var own = await db.OrganizationPaymentMethods
                .AsNoTracking()
                .Where(m => m.OrganizationUuid == orgUuid)
                .OrderBy(m => m.Provider)
                .ToListAsync(cancellationToken);

            if (own.Count > 0)
            {
                return own.Select(m => new PaymentMethodOption(
                        m.Provider,
                        byProvider.GetValueOrDefault(m.Provider)?.Type ?? PaymentProviderType.Invoice,
                        byProvider.GetValueOrDefault(m.Provider)?.Name ?? m.Provider.ToString(),
                        m.Active,
                        m.AdminOnly,
                        m.IsDefault))
                    .ToList();
            }
        }

        return globals
            .Select(m => new PaymentMethodOption(m.Provider, m.Type, m.Name, m.Active, m.AdminOnly, m.IsDefault))
            .ToList();
    }
}

/// <summary>A payment method as one organization offers it.</summary>
public sealed record PaymentMethodOption(
    PaymentProvider Provider,
    PaymentProviderType Type,
    string Name,
    bool Active,
    bool AdminOnly,
    bool IsDefault);
