#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace Eventuras.Services.Invoicing.Customers;

/// <summary>
///     A field that differs: the value in the accounting system, the one in Eventuras,
///     and whether the accounting system gets the Eventuras value.
/// </summary>
public sealed record CustomerFieldChange(CustomerField Field, string? Current, string? Wanted, bool Applied);

/// <summary>
///     Which differing fields Eventuras may overwrite in the accounting system.
///     An empty field there is always filled in.
/// </summary>
public sealed record CustomerSyncPolicy(
    IReadOnlySet<CustomerField> OverwriteForPersons,
    IReadOnlySet<CustomerField> OverwriteForOrganizations)
{
    /// <summary>
    ///     A person is the source of their own details. An organization's customer card
    ///     serves every invoice to it, so one registration must not redirect them.
    /// </summary>
    public static CustomerSyncPolicy Default { get; } = new(
        new HashSet<CustomerField> { CustomerField.Name, CustomerField.Email, CustomerField.Address },
        new HashSet<CustomerField>());

    /// <summary>The fields someone chose to overwrite, whoever the payer is.</summary>
    public static CustomerSyncPolicy Overwrite(IEnumerable<CustomerField> fields)
    {
        var set = fields.ToHashSet();
        return new CustomerSyncPolicy(set, set);
    }

    public bool MayOverwrite(CustomerField field, bool isOrganization) =>
        (isOrganization ? OverwriteForOrganizations : OverwriteForPersons).Contains(field);
}

/// <summary>Compares a customer in an accounting system with the payer in Eventuras.</summary>
public static class CustomerReconciler
{
    /// <summary>
    ///     The customer to save, and the fields that differ. Unchanged when nothing may be applied.
    /// </summary>
    public static (CustomerDetails Result, IReadOnlyList<CustomerFieldChange> Changes) Reconcile(
        CustomerDetails current, CustomerDetails wanted, CustomerSyncPolicy policy)
    {
        var changes = new List<CustomerFieldChange>();
        var isOrganization = current.IsOrganization;

        bool Decide(CustomerField field, string? currentValue, string? wantedValue, bool currentEmpty, bool differs)
        {
            if (!differs)
            {
                return false;
            }

            var apply = currentEmpty || policy.MayOverwrite(field, isOrganization);
            changes.Add(new CustomerFieldChange(field, currentValue, wantedValue, apply));
            return apply;
        }

        var result = current;

        if (Decide(CustomerField.Name, current.Name, wanted.Name, string.IsNullOrWhiteSpace(current.Name),
                !Same(current.Name, wanted.Name)))
        {
            result = result with { Name = wanted.Name };
        }

        if (wanted.Email != null && Decide(CustomerField.Email, current.Email, wanted.Email, current.Email == null,
                !Same(current.Email, wanted.Email)))
        {
            result = result with { Email = wanted.Email };
        }

        if (!wanted.Address.IsEmpty && Decide(CustomerField.Address, Format(current.Address),
                Format(wanted.Address), current.Address.IsEmpty, !SameAddress(current.Address, wanted.Address)))
        {
            result = result with { Address = wanted.Address };
        }

        if (Decide(CustomerField.Delivery, current.Delivery.ToString(), wanted.Delivery.ToString(), false,
                current.Delivery != wanted.Delivery))
        {
            result = result with { Delivery = wanted.Delivery };
        }

        return (result, changes);
    }

    private static string? Format(CustomerAddress address)
    {
        if (address.IsEmpty)
        {
            return null;
        }

        var place = string.Join(' ', new[] { address.ZipCode, address.City }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return string.Join(", ", new[] { address.Line1, place, address.CountryCode }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private static bool Same(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SameAddress(CustomerAddress a, CustomerAddress b) =>
        Same(a.Line1, b.Line1) && Same(a.ZipCode, b.ZipCode) && Same(a.City, b.City) &&
        Same(a.CountryCode ?? "NO", b.CountryCode ?? "NO");
}
