using System.Linq;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Eventuras.Services.Organizations;

/// <summary>Gives an organization its own copy of the global payment methods.</summary>
public static class OrganizationPaymentMethodDefaults
{
    /// <summary>Adds the methods the organization doesn't have yet. Doesn't save.</summary>
    public static async Task AddMissingAsync(ApplicationDbContext db, int organizationId)
    {
        var existing = await db.OrganizationPaymentMethods
            .Where(m => m.OrganizationId == organizationId)
            .Select(m => m.Provider)
            .ToListAsync();

        var missing = await db.PaymentMethods
            .AsNoTracking()
            .Where(p => !existing.Contains(p.Provider))
            .ToListAsync();

        db.OrganizationPaymentMethods.AddRange(missing.Select(p => new OrganizationPaymentMethod
        {
            OrganizationId = organizationId,
            Provider = p.Provider,
            Active = p.Active,
            AdminOnly = p.AdminOnly,
            IsDefault = p.IsDefault
        }));
    }
}
