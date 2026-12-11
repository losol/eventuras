#nullable enable

using System;
using System.Collections.Generic;

namespace Eventuras.Services.Invoicing.Customers;

/// <summary>A field that differs, and whether the accounting system gets the Eventuras value.</summary>
public sealed record CustomerFieldChange(CustomerField Field, bool Applied);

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

        bool Decide(CustomerField field, bool currentEmpty, bool differs)
        {
            if (!differs)
            {
                return false;
            }

            var apply = currentEmpty || policy.MayOverwrite(field, isOrganization);
            changes.Add(new CustomerFieldChange(field, apply));
            return apply;
        }

        var result = current;

        if (Decide(CustomerField.Name, string.IsNullOrWhiteSpace(current.Name),
                !Same(current.Name, wanted.Name)))
        {
            result = result with { Name = wanted.Name };
        }

        if (wanted.Email != null && Decide(CustomerField.Email, current.Email == null,
                !Same(current.Email, wanted.Email)))
        {
            result = result with { Email = wanted.Email };
        }

        if (!wanted.Address.IsEmpty && Decide(CustomerField.Address, current.Address.IsEmpty,
                !SameAddress(current.Address, wanted.Address)))
        {
            result = result with { Address = wanted.Address };
        }

        if (Decide(CustomerField.Delivery, false, current.Delivery != wanted.Delivery))
        {
            result = result with { Delivery = wanted.Delivery };
        }

        return (result, changes);
    }

    private static bool Same(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SameAddress(CustomerAddress a, CustomerAddress b) =>
        Same(a.Line1, b.Line1) && Same(a.ZipCode, b.ZipCode) && Same(a.City, b.City) &&
        Same(a.CountryCode ?? "NO", b.CountryCode ?? "NO");
}
