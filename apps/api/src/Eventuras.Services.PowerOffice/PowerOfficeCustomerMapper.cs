#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.Services.PowerOffice;

/// <summary>
///     Pure mapping and matching rules for PowerOffice v2 customers, kept apart from
///     <see cref="PowerOfficeService" /> so they can be tested without the PowerOffice API.
/// </summary>
public static class PowerOfficeCustomerMapper
{
    /// <summary>
    ///     Keeps only the digits of an organization number, so "NO 974 760 673 MVA"
    ///     becomes "974760673". Returns null when no digits are left.
    /// </summary>
    public static string? NormalizeVatNumber(string? vatNumber) =>
        CustomerDetails.NormalizeVatNumber(vatNumber);

    /// <summary>The organization's customer among those PowerOffice found, preferring active ones.</summary>
    public static PowerOfficeCustomer? SelectOrganization(IEnumerable<PowerOfficeCustomer> customers,
        string vatNumber) =>
        customers
            .Where(c => NormalizeVatNumber(c.OrganizationNumber) == vatNumber)
            .OrderBy(c => c.IsArchived == true)
            .FirstOrDefault();

    /// <summary>
    ///     Picks the customer a private payer's invoice goes to, from customers that share
    ///     the payer's email. Organization customers are skipped: their email belongs to a
    ///     contact person, who may also register and pay privately.
    /// </summary>
    public static PowerOfficeCustomer? SelectPrivateCustomerByEmail(
        IEnumerable<PowerOfficeCustomer> customersWithEmail) =>
        customersWithEmail
            .Where(c => string.IsNullOrWhiteSpace(c.OrganizationNumber))
            .OrderBy(c => c.IsArchived == true)
            .FirstOrDefault();

    public static bool HasEmail(PowerOfficeCustomer customer, string email) =>
        string.Equals(customer.EmailAddress?.Trim(), email, StringComparison.OrdinalIgnoreCase)
        || string.Equals(customer.InvoiceEmailAddress?.Trim(), email, StringComparison.OrdinalIgnoreCase);

    /// <summary>Builds a new PowerOffice customer from the invoice payer.</summary>
    public static PowerOfficeCustomer CreateCustomer(InvoiceInfo info) =>
        CreateCustomer(CustomerDetails.FromInvoice(info));

    /// <summary>
    ///     Builds a new PowerOffice customer. An organization is a company with EHF delivery
    ///     when requested; a person gets first and last name and PDF by email.
    /// </summary>
    public static PowerOfficeCustomer CreateCustomer(CustomerDetails details)
    {
        var customer = new PowerOfficeCustomer
        {
            OrganizationNumber = details.VatNumber,
            EmailAddress = details.Email,
            InvoiceEmailAddress = details.Email,
            MailAddress = ToAddress(details.Address),
            InvoiceDeliveryType = ToDeliveryType(details.Delivery) ?? PowerOfficeInvoiceDeliveryType.PdfByEmail
        };

        // v2 requires first and last name for a person; a one-word name is created as a company instead.
        if (!details.IsOrganization && SplitName(details.Name) is { } split)
        {
            customer.IsPerson = true;
            customer.FirstName = split.First;
            customer.LastName = split.Last;
        }
        else
        {
            customer.IsPerson = false;
            customer.Name = details.Name;
        }

        return customer;
    }

    /// <summary>The PowerOffice customer as Eventuras compares it with a payer.</summary>
    public static CustomerDetails ToDetails(PowerOfficeCustomer customer) =>
        new(
            NullIfEmpty(customer.Name)
            ?? string.Join(' ', new[] { customer.FirstName, customer.LastName }.Where(p => !string.IsNullOrWhiteSpace(p))),
            NullIfEmpty(customer.InvoiceEmailAddress) ?? NullIfEmpty(customer.EmailAddress),
            NormalizeVatNumber(customer.OrganizationNumber),
            new CustomerAddress(
                NullIfEmpty(customer.MailAddress?.AddressLine1),
                NullIfEmpty(customer.MailAddress?.ZipCode),
                NullIfEmpty(customer.MailAddress?.City),
                NullIfEmpty(customer.MailAddress?.CountryCode)),
            customer.InvoiceDeliveryType switch
            {
                PowerOfficeInvoiceDeliveryType.EHF => InvoiceDelivery.Ehf,
                PowerOfficeInvoiceDeliveryType.PdfByEmail or null => InvoiceDelivery.Email,
                _ => InvoiceDelivery.Other
            });

    /// <summary>
    ///     JSON Patch operations that bring the customer in line with the details, for the
    ///     fields that differ. The organization number is left as it is.
    /// </summary>
    public static List<PowerOfficePatchOperation> BuildPatch(PowerOfficeCustomer existing, CustomerDetails updated)
    {
        var current = ToDetails(existing);
        var operations = new List<PowerOfficePatchOperation>();

        if (current.Name != updated.Name)
        {
            if (existing.IsPerson == true && SplitName(updated.Name) is { } split)
            {
                operations.Add(PowerOfficePatchOperation.Replace("/FirstName", split.First));
                operations.Add(PowerOfficePatchOperation.Replace("/LastName", split.Last));
            }
            else
            {
                operations.Add(PowerOfficePatchOperation.Replace("/Name", updated.Name));
            }
        }

        if (current.Email != updated.Email)
        {
            operations.Add(PowerOfficePatchOperation.Replace("/EmailAddress", updated.Email));
            operations.Add(PowerOfficePatchOperation.Replace("/InvoiceEmailAddress", updated.Email));
        }

        if (current.Address != updated.Address)
        {
            if (existing.MailAddress == null)
            {
                operations.Add(PowerOfficePatchOperation.Replace("/MailAddress", ToAddress(updated.Address, true)));
            }
            else
            {
                operations.Add(PowerOfficePatchOperation.Replace("/MailAddress/AddressLine1", updated.Address.Line1));
                operations.Add(PowerOfficePatchOperation.Replace("/MailAddress/ZipCode", updated.Address.ZipCode));
                operations.Add(PowerOfficePatchOperation.Replace("/MailAddress/City", updated.Address.City));
                operations.Add(PowerOfficePatchOperation.Replace("/MailAddress/CountryCode", updated.Address.CountryCode));
            }
        }

        if (current.Delivery != updated.Delivery && ToDeliveryType(updated.Delivery) is { } delivery)
        {
            operations.Add(PowerOfficePatchOperation.Replace("/InvoiceDeliveryType", delivery.ToString()));
        }

        return operations;
    }

    // A new v2 address needs zip code and city; without them the customer is created without an address.
    private static PowerOfficeAddress? ToAddress(CustomerAddress address, bool always = false) =>
        always || (address.ZipCode != null && address.City != null)
            ? new PowerOfficeAddress
            {
                AddressLine1 = address.Line1,
                ZipCode = address.ZipCode,
                City = address.City,
                CountryCode = address.CountryCode
            }
            : null;

    private static PowerOfficeInvoiceDeliveryType? ToDeliveryType(InvoiceDelivery delivery) =>
        delivery switch
        {
            InvoiceDelivery.Ehf => PowerOfficeInvoiceDeliveryType.EHF,
            InvoiceDelivery.Email => PowerOfficeInvoiceDeliveryType.PdfByEmail,
            _ => null
        };

    // Norwegian names put middle names before the surname: "Kari Anne Nordmann" is Kari Anne + Nordmann.
    private static (string First, string Last)? SplitName(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? null : (string.Join(' ', parts[..^1]), parts[^1]);
    }

    // PowerOffice rejects empty strings in optional fields with a validation error.
    internal static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>
    ///     A note saying who changed the customer from Eventuras and how, or null when
    ///     nothing was overwritten. Filling an empty field counts as a change.
    /// </summary>
    public static string? DescribeChanges(IEnumerable<CustomerFieldChange> changes, string? changedBy)
    {
        var applied = changes.Where(c => c.Applied).ToList();
        if (applied.Count == 0)
        {
            return null;
        }

        var who = string.IsNullOrWhiteSpace(changedBy) ? "" : $" av {changedBy.Trim()}";
        var lines = applied.Select(c => $"{FieldName(c.Field)}: {c.Current ?? "(tom)"} → {c.Wanted ?? "(tom)"}");
        return $"Kundeopplysninger oppdatert fra Eventuras{who}:\n" + string.Join("\n", lines);
    }

    private static string FieldName(CustomerField field) => field switch
    {
        CustomerField.Name => "Navn",
        CustomerField.Email => "E-post",
        CustomerField.Address => "Adresse",
        CustomerField.Delivery => "Levering",
        _ => field.ToString()
    };
}
