#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.Auth;
using Eventuras.Services.Exceptions;
using Eventuras.Services.Orders;
using Eventuras.Services.Organizations;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NodaTime;

namespace Eventuras.Services.Search;

internal class GlobalSearchService : IGlobalSearchService
{
    private const string Separator = " · ";

    private readonly ICurrentOrganizationAccessorService _currentOrganizationAccessorService;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GlobalSearchService(
        ApplicationDbContext db,
        ICurrentOrganizationAccessorService currentOrganizationAccessorService,
        IHttpContextAccessor httpContextAccessor)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentOrganizationAccessorService = currentOrganizationAccessorService ??
                                              throw new ArgumentNullException(
                                                  nameof(currentOrganizationAccessorService));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public async Task<IReadOnlyList<SearchResultGroup>> SearchAsync(SearchRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var q = request.Query?.Trim().ToLower() ?? "";
        if (q.Length < SearchRequest.MinQueryLength)
        {
            throw new InputException(
                $"Search query must be at least {SearchRequest.MinQueryLength} characters.");
        }

        if (q.Length > SearchRequest.MaxQueryLength)
        {
            throw new InputException(
                $"Search query must be at most {SearchRequest.MaxQueryLength} characters.");
        }

        var limit = Math.Clamp(request.Limit, 1, SearchRequest.MaxLimit);
        var principal = _httpContextAccessor.HttpContext!.User;
        var userId = principal.IsAnonymous() ? null : principal.GetUserId();

        var org = await _currentOrganizationAccessorService.GetCurrentOrganizationAsync(
            new OrganizationRetrievalOptions { LoadMembers = true }, cancellationToken);
        var adminOrg = IsAdminOf(principal, org) ? org : null;

        // Public results follow the site's organization when one is resolved, as the public events list does.
        int? siteOrgId = org is { IsRoot: false } ? org.OrganizationId : null;

        bool Wants(SearchResultType type) => request.Types.Count == 0 || request.Types.Contains(type);

        var groups = new List<SearchResultGroup>();

        if (Wants(SearchResultType.Event))
        {
            groups.Add(adminOrg != null
                ? await SearchEventsAsync(q, limit, adminOrg.OrganizationId, true, cancellationToken)
                : await SearchEventsAsync(q, limit, siteOrgId, false, cancellationToken));
        }

        if (Wants(SearchResultType.Collection))
        {
            groups.Add(await SearchCollectionsAsync(q, limit, adminOrg?.OrganizationId ?? siteOrgId,
                adminOrg != null, cancellationToken));
        }

        if (userId.HasValue && Wants(SearchResultType.MyRegistration))
        {
            groups.Add(await SearchMyRegistrationsAsync(q, limit, userId.Value, siteOrgId, cancellationToken));
        }

        if (adminOrg != null)
        {
            if (Wants(SearchResultType.User))
            {
                groups.Add(await SearchUsersAsync(q, limit, adminOrg.OrganizationId, cancellationToken));
            }

            if (Wants(SearchResultType.Registration))
            {
                groups.Add(await SearchRegistrationsAsync(q, limit, adminOrg.OrganizationId, cancellationToken));
            }

            if (Wants(SearchResultType.Order))
            {
                groups.Add(await SearchOrdersAsync(q, limit, adminOrg.OrganizationId, cancellationToken));
            }
        }

        return groups;
    }

    private static bool IsAdminOf(System.Security.Claims.ClaimsPrincipal principal, Organization? org)
    {
        if (org == null || principal.IsAnonymous())
        {
            return false;
        }

        if (principal.IsSystemAdmin())
        {
            return true;
        }

        var userId = principal.GetUserId();
        return principal.IsAdmin() &&
               org.Members?.Any(m => m.UserId == userId && m.HasRole(Roles.Admin)) == true;
    }

    private async Task<SearchResultGroup> SearchEventsAsync(string q, int limit, int? organizationId,
        bool admin, CancellationToken cancellationToken)
    {
        var query = _db.EventInfos.AsNoTracking()
            .Where(e => !e.Archived && e.Title != null && e.Title.ToLower().Contains(q));

        if (!admin)
        {
            query = query.Where(e => e.Status != EventInfo.EventInfoStatus.Draft);
        }

        if (organizationId.HasValue)
        {
            query = query.Where(e => e.OrganizationId == organizationId.Value);
        }

        // Upcoming first (soonest first), then past (latest first). Events stay upcoming for a day after they end.
        var cutoff = SystemClock.Instance.Today().PlusDays(-1);
        var rows = await query
            .OrderByDescending(e => e.DateStart >= cutoff || e.DateEnd >= cutoff)
            .ThenBy(e => e.DateStart >= cutoff || e.DateEnd >= cutoff ? e.DateStart : null)
            .ThenByDescending(e => e.DateStart)
            .ThenBy(e => e.EventInfoId)
            .Take(limit)
            .Select(e => new
            {
                e.EventInfoId,
                e.Uuid,
                e.Title,
                e.Slug,
                e.Status,
                e.DateStart,
                e.DateEnd,
                e.Location,
                e.City
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(e => new SearchResultItem(
                SearchResultType.Event,
                e.EventInfoId.ToString(CultureInfo.InvariantCulture),
                e.Uuid,
                e.Title,
                Join(FormatDates(e.DateStart, e.DateEnd), FirstNonBlank(e.Location, e.City)),
                e.Status != EventInfo.EventInfoStatus.Draft ? $"/events/{e.EventInfoId}/{e.Slug}" : null,
                admin ? $"/admin/events/{e.EventInfoId}" : null))
            .ToList();

        return await GroupAsync(SearchResultType.Event, items, limit, query, cancellationToken);
    }

    private async Task<SearchResultGroup> SearchCollectionsAsync(string q, int limit, int? organizationId,
        bool admin, CancellationToken cancellationToken)
    {
        var query = _db.EventCollections.AsNoTracking()
            .Where(c => !c.Archived && c.Name.ToLower().Contains(q));

        if (organizationId.HasValue)
        {
            query = query.Where(c => c.OrganizationId == organizationId.Value);
        }

        var rows = await query
            .OrderBy(c => c.Name)
            .ThenBy(c => c.CollectionId)
            .Take(limit)
            .Select(c => new { c.CollectionId, c.Uuid, c.Name, c.Slug })
            .ToListAsync(cancellationToken);

        var items = rows.Select(c => new SearchResultItem(
                SearchResultType.Collection,
                c.CollectionId.ToString(CultureInfo.InvariantCulture),
                c.Uuid,
                c.Name,
                null,
                string.IsNullOrWhiteSpace(c.Slug)
                    ? $"/collections/{c.CollectionId}"
                    : $"/collections/{c.CollectionId}/{c.Slug}",
                admin ? $"/admin/collections/{c.CollectionId}" : null))
            .ToList();

        return await GroupAsync(SearchResultType.Collection, items, limit, query, cancellationToken);
    }

    private async Task<SearchResultGroup> SearchMyRegistrationsAsync(string q, int limit, Guid userId,
        int? organizationId, CancellationToken cancellationToken)
    {
        var query = _db.Registrations.AsNoTracking()
            .Where(r => r.UserId == userId &&
                        r.EventInfo.Title != null && r.EventInfo.Title.ToLower().Contains(q));

        if (organizationId.HasValue)
        {
            query = query.Where(r => r.EventInfo.OrganizationId == organizationId.Value);
        }

        var rows = await query
            .OrderByDescending(r => r.EventInfo.DateStart)
            .ThenByDescending(r => r.RegistrationId)
            .Take(limit)
            .Select(r => new { r.RegistrationId, r.Uuid, r.EventInfoId, r.EventInfo.Title, r.Status })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new SearchResultItem(
                SearchResultType.MyRegistration,
                r.RegistrationId.ToString(CultureInfo.InvariantCulture),
                r.Uuid,
                r.Title,
                r.Status.ToString(),
                $"/user/events/{r.EventInfoId}",
                null))
            .ToList();

        return await GroupAsync(SearchResultType.MyRegistration, items, limit, query, cancellationToken);
    }

    private async Task<SearchResultGroup> SearchUsersAsync(string q, int limit, int organizationId,
        CancellationToken cancellationToken)
    {
        // Members of the organization, as the admin users list scopes them.
        var query = _db.Users.AsNoTracking()
            .Where(u => !u.Archived &&
                        u.OrganizationMembership.Any(m => m.OrganizationId == organizationId))
            .Where(u =>
                (u.GivenName != null && u.GivenName.ToLower().Contains(q)) ||
                (u.FamilyName != null && u.FamilyName.ToLower().Contains(q)) ||
                (u.GivenName + " " + u.FamilyName).ToLower().Contains(q) ||
                u.Email.ToLower().Contains(q) ||
                (u.PhoneNumber != null && u.PhoneNumber.ToLower().Contains(q)));

        var rows = await query
            .OrderBy(u => u.GivenName)
            .ThenBy(u => u.FamilyName)
            .ThenBy(u => u.Id)
            .Take(limit)
            .Select(u => new { u.Id, u.GivenName, u.MiddleName, u.FamilyName, u.Email })
            .ToListAsync(cancellationToken);

        var items = rows.Select(u => new SearchResultItem(
                SearchResultType.User,
                u.Id.ToString(),
                u.Id,
                FirstNonBlank(FullName(u.GivenName, u.MiddleName, u.FamilyName), u.Email) ?? "",
                u.Email,
                null,
                $"/admin/users/{u.Id}"))
            .ToList();

        return await GroupAsync(SearchResultType.User, items, limit, query, cancellationToken);
    }

    private async Task<SearchResultGroup> SearchRegistrationsAsync(string q, int limit, int organizationId,
        CancellationToken cancellationToken)
    {
        var query = _db.Registrations.AsNoTracking()
            .Where(r => r.EventInfo.OrganizationId == organizationId)
            .AddFilter(new RegistrationFilter { Search = q });

        var rows = await query
            .OrderByDescending(r => r.RegistrationTime)
            .ThenByDescending(r => r.RegistrationId)
            .Take(limit)
            .Select(r => new
            {
                r.RegistrationId,
                r.Uuid,
                r.ParticipantName,
                r.User.GivenName,
                r.User.MiddleName,
                r.User.FamilyName,
                EventTitle = r.EventInfo.Title,
                r.Status
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new SearchResultItem(
                SearchResultType.Registration,
                r.RegistrationId.ToString(CultureInfo.InvariantCulture),
                r.Uuid,
                $"#{r.RegistrationId}",
                Join(FirstNonBlank(r.ParticipantName, FullName(r.GivenName, r.MiddleName, r.FamilyName)),
                    r.EventTitle, r.Status.ToString()),
                null,
                $"/admin/registrations/{r.RegistrationId}"))
            .ToList();

        return await GroupAsync(SearchResultType.Registration, items, limit, query, cancellationToken);
    }

    private async Task<SearchResultGroup> SearchOrdersAsync(string q, int limit, int organizationId,
        CancellationToken cancellationToken)
    {
        var query = _db.Orders.AsNoTracking()
            .WithFilter(new OrderListFilter { Search = q, OrganizationId = organizationId });

        var rows = await query
            .OrderByDescending(o => o.OrderTime)
            .ThenByDescending(o => o.OrderId)
            .Take(limit)
            .Select(o => new
            {
                o.OrderId,
                o.Uuid,
                o.CustomerName,
                o.User.GivenName,
                o.User.MiddleName,
                o.User.FamilyName,
                o.Status,
                Total = o.OrderLines.Any()
                    ? o.OrderLines.Sum(l => (l.Price + l.Price * l.VatPercent * 0.01m) * l.Quantity)
                    : (decimal?)null
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(o => new SearchResultItem(
                SearchResultType.Order,
                o.OrderId.ToString(CultureInfo.InvariantCulture),
                o.Uuid,
                $"#{o.OrderId}",
                Join(FirstNonBlank(o.CustomerName, FullName(o.GivenName, o.MiddleName, o.FamilyName)),
                    o.Status.ToString(),
                    o.Total?.ToString("0.00", CultureInfo.InvariantCulture)),
                null,
                $"/admin/orders/{o.OrderId}"))
            .ToList();

        return await GroupAsync(SearchResultType.Order, items, limit, query, cancellationToken);
    }

    // Counts only when the page is full; otherwise the items are the total.
    private static async Task<SearchResultGroup> GroupAsync<T>(SearchResultType type,
        List<SearchResultItem> items, int limit, IQueryable<T> query, CancellationToken cancellationToken)
    {
        var total = items.Count < limit ? items.Count : await query.CountAsync(cancellationToken);
        return new SearchResultGroup(type, total, items);
    }

    private static string? FormatDates(LocalDate? start, LocalDate? end)
    {
        if (!start.HasValue)
        {
            return null;
        }

        var from = start.Value.ToString("uuuu-MM-dd", CultureInfo.InvariantCulture);
        return end.HasValue && end.Value != start.Value
            ? $"{from} – {end.Value.ToString("uuuu-MM-dd", CultureInfo.InvariantCulture)}"
            : from;
    }

    private static string? FullName(string? given, string? middle, string? family) =>
        string.Join(" ", new[] { given, middle, family }.Where(s => !string.IsNullOrWhiteSpace(s)));

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string? Join(params string?[] parts)
    {
        var present = parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
        return present.Length == 0 ? null : string.Join(Separator, present);
    }
}
