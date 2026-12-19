using System;
using System.Linq;
using Eventuras.Domain;
using Microsoft.EntityFrameworkCore;

namespace Eventuras.Services.Orders;

public static class OrdersQueryableExtensions
{
    public static IQueryable<Order> HavingOrganization(this IQueryable<Order> query, Organization organization)
    {
        if (organization == null)
        {
            throw new ArgumentNullException(nameof(organization));
        }

        return query.Where(o => o.Registration.EventInfo.OrganizationId == organization.OrganizationId);
    }

    public static IQueryable<Order> WithOptions(
        this IQueryable<Order> query,
        OrderRetrievalOptions options)
    {
        if (options.IncludeRegistration)
        {
            query = query.Include(o => o.Registration);
        }

        if (options.IncludeUser)
        {
            query = query
                .Include(o => o.User)
                .Include(o => o.Registration)
                .ThenInclude(r => r.User);
        }

        if (options.IncludeEvent)
        {
            query = query.Include(o => o.Registration)
                .ThenInclude(r => r.EventInfo);
        }

        if (options.IncludeOrderLines)
        {
            query = query.Include(o => o.OrderLines)
                .ThenInclude(l => l.Product);

            query = query.Include(o => o.OrderLines)
                .ThenInclude(l => l.ProductVariant);
        }

        if (options.IncludeInvoice)
        {
            query = query.Include(o => o.Invoice);
        }

        return query;
    }

    public static IQueryable<Order> WithFilter(
        this IQueryable<Order> query,
        OrderListFilter filter)
    {
        if (filter.UserId.HasValue)
        {
            query = query.Where(o => o.UserId == filter.UserId.Value);
        }

        if (filter.RegistrationId.HasValue)
        {
            query = query.Where(o => o.RegistrationId == filter.RegistrationId);
        }

        if (filter.EventId.HasValue)
        {
            query = query.Where(o => o.Registration.EventInfoId == filter.EventId);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(o => o.Status == filter.Status);
        }

        if (filter.Statuses is { Length: > 0 })
        {
            query = query.Where(o => filter.Statuses.Contains(o.Status));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var q = filter.Search.Trim().ToLower();
            var hasId = int.TryParse(q, out var id);

            // Contains is translated with escaped wildcards, and works on the in-memory provider too.
            query = query.Where(o =>
                (hasId && o.OrderId == id) ||
                (o.CustomerName != null && o.CustomerName.ToLower().Contains(q)) ||
                (o.CustomerEmail != null && o.CustomerEmail.ToLower().Contains(q)) ||
                (o.User.GivenName != null && o.User.GivenName.ToLower().Contains(q)) ||
                (o.User.FamilyName != null && o.User.FamilyName.ToLower().Contains(q)) ||
                (o.User.GivenName + " " + o.User.FamilyName).ToLower().Contains(q) ||
                o.User.Email.ToLower().Contains(q) ||
                (o.Registration.EventInfo.Title != null && o.Registration.EventInfo.Title.ToLower().Contains(q)));
        }

        if (filter.OrganizationId.HasValue)
        {
            query = query.Where(o => o.Registration.EventInfo.OrganizationId == filter.OrganizationId);
        }

        return query;
    }

    public static IQueryable<Order> WithOrder(
        this IQueryable<Order> query,
        OrderListOrder order,
        bool descending = false)
    {
        switch (order)
        {
            case OrderListOrder.Time:
                query = descending
                    ? query.OrderByDescending(o => o.OrderTime).ThenByDescending(o => o.OrderId)
                    : query.OrderBy(o => o.OrderTime).ThenBy(o => o.OrderId);
                break;
        }

        return query;
    }
}
