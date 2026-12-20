using System;
using System.Collections.Generic;
using System.Linq;
using Eventuras.Domain;
using Eventuras.Services.Exceptions;
using NodaTime;

namespace Eventuras.Services.Invoicing;

internal static class OrderCollectionExtensions
{
    private const int MaxListedProblems = 5;

    /// <summary>Checks that the orders can share one invoice, naming each order that can't.</summary>
    /// <remarks>Callers load registration, event, user and order lines, so null here means missing.</remarks>
    /// <exception cref="InvalidOperationServiceException">The orders can't be invoiced together.</exception>
    public static void Check(this IReadOnlyCollection<Order> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        if (orders.Count == 0)
        {
            throw new InvalidOperationServiceException("No orders to invoice.");
        }

        var problems = orders.Select(Problem).Where(p => p != null).ToList();
        if (problems.Count > 0)
        {
            var listed = string.Join(" ", problems.Take(MaxListedProblems));
            var more = problems.Count - MaxListedProblems;
            throw new InvalidOperationServiceException(
                more > 0 ? $"{listed} {more} more orders can't be invoiced." : listed);
        }

        var methods = orders.Select(o => o.PaymentMethod).Distinct().ToList();
        if (methods.Count > 1)
        {
            throw new InvalidOperationServiceException(
                $"The orders have different payment methods ({string.Join(", ", methods)}), " +
                "so they can't share an invoice.");
        }
    }

    private static string Problem(Order order) => order switch
    {
        { Registration: null } => $"Order {order.OrderId} has no registration.",
        { Registration.EventInfo: null } => $"Order {order.OrderId} has no event.",
        { Registration.User: null } => $"Order {order.OrderId} has no user.",
        { OrderLines: null or [] } => $"Order {order.OrderId} has no order lines.",
        _ => null
    };

    public static string FirstFilled(this IEnumerable<Order> orders, Func<Order, string> selector) =>
        orders.Select(selector)
            .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

    public static LocalDate? CalculateDueDate(this IEnumerable<Order> orders) =>
        orders
            .Select(o => o.Registration.EventInfo)
            .Select(e => e.LastCancellationDate ?? e.LastRegistrationDate ?? e.DateStart)
            .Where(date => date != null)
            .Min();
}
