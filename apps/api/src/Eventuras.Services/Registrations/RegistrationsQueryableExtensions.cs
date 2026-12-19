using System.Linq;
using Eventuras.Domain;
using Microsoft.EntityFrameworkCore;

namespace Eventuras.Services.Registrations;

internal static class RegistrationsQueryableExtensions
{
    public static IQueryable<Registration> AddFilter(
        this IQueryable<Registration> query,
        RegistrationFilter filter)
    {
        if (filter == null)
        {
            return query;
        }

        if (filter.ActiveUsersOnly)
        {
            query = query.Where(r => !r.User.Archived);
        }

        if (filter.HavingEmailConfirmedOnly)
        {
            query = query.Where(r => r.User.EmailConfirmed);
        }

        if (filter.HavingCertificateOnly)
        {
            query = query.Where(r => r.CertificateId.HasValue);
        }

        if (filter.HavingNoCertificateOnly)
        {
            query = query.Where(r => !r.CertificateId.HasValue);
        }

        if (filter.EventInfoId.HasValue)
        {
            query = query.Where(r => r.EventInfoId == filter.EventInfoId);
        }

        if (filter.CertificateId.HasValue)
        {
            query = query.Where(r => r.CertificateId == filter.CertificateId);
        }

        if (filter.ProductIds.Any())
        {
            query = query.Where(r => r.Orders.Any(o => o.OrderLines
                .Any(l => l.ProductId.HasValue &&
                          filter.ProductIds.Contains(l.ProductId.Value))));
        }

        if (filter.UserId.HasValue)
        {
            query = query.Where(r => r.UserId == filter.UserId.Value);
        }

        if (filter.HavingStatuses.Any())
        {
            query = query.Where(r => filter.HavingStatuses.Contains(r.Status));
        }

        if (filter.HavingTypes.Any())
        {
            query = query.Where(r => filter.HavingTypes.Contains(r.Type));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var q = filter.Search.Trim().ToLower();
            var hasId = int.TryParse(q, out var id);

            // Contains is translated with escaped wildcards, and works on the in-memory provider too.
            query = query.Where(r =>
                (hasId && r.RegistrationId == id) ||
                (r.ParticipantName != null && r.ParticipantName.ToLower().Contains(q)) ||
                (r.User.GivenName != null && r.User.GivenName.ToLower().Contains(q)) ||
                (r.User.FamilyName != null && r.User.FamilyName.ToLower().Contains(q)) ||
                (r.User.GivenName + " " + r.User.FamilyName).ToLower().Contains(q) ||
                r.User.Email.ToLower().Contains(q) ||
                (r.EventInfo.Title != null && r.EventInfo.Title.ToLower().Contains(q)));
        }

        return query;
    }

    public static IQueryable<Registration> WithOptions(
        this IQueryable<Registration> query,
        RegistrationRetrievalOptions options)
    {
        if (options == null)
        {
            return query;
        }

        if (!options.ForUpdate)
        {
            query = query.AsNoTracking();
        }

        if (options.LoadUser)
        {
            query = query.Include(r => r.User);
        }

        if (options.LoadEventInfo)
        {
            query = query.Include(r => r.EventInfo);
        }

        if (options.LoadEventOrganization)
        {
            query = query.Include(r => r.EventInfo)
                .ThenInclude(e => e.Organization);
        }

        if (options.LoadEventOrganizer)
        {
            query = query.Include(r => r.EventInfo)
                .ThenInclude(e => e.OrganizerUser);
        }

        if (options.LoadOrders)
        {
            query = query.Include(r => r.Orders)
                .ThenInclude(o => o.OrderLines);
        }

        if (options.LoadProducts)
        {
            query = query.Include(r => r.Orders)
                .ThenInclude(o => o.OrderLines)
                .ThenInclude(l => l.Product);

            query = query.Include(r => r.Orders)
                .ThenInclude(o => o.OrderLines)
                .ThenInclude(l => l.ProductVariant);
        }

        if (options.LoadCertificate)
        {
            query = query.Include(r => r.Certificate)
                .ThenInclude(c => c.IssuingOrganization);

            query = query.Include(r => r.Certificate)
                .ThenInclude(c => c.IssuingUser);
        }

        return query;
    }

    public static IQueryable<Registration> AddOrder(
        this IQueryable<Registration> query,
        RegistrationListOrder order,
        bool descending = false)
    {
        switch (order)
        {
            case RegistrationListOrder.RegistrationTime:
                // Registrations without a time go last either way.
                var byTime = query.OrderBy(r => r.RegistrationTime == null);
                query = descending
                    ? byTime.ThenByDescending(r => r.RegistrationTime).ThenByDescending(r => r.RegistrationId)
                    : byTime.ThenBy(r => r.RegistrationTime).ThenBy(r => r.RegistrationId);
                break;
        }

        return query;
    }
}
