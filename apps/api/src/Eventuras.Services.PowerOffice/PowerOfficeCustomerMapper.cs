#nullable enable annotations
using System.Collections.Generic;
using System.Linq;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using GoApi.Common;
using GoApi.Core;
using GoApi.Party;

namespace Eventuras.Services.PowerOffice;

/// <summary>
///     Pure mapping and matching rules for PowerOffice customers, kept apart from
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

    /// <summary>
    ///     Picks the customer a private payer's invoice goes to, from customers that share
    ///     the payer's email. Organization customers are skipped: their email belongs to a
    ///     contact person, who may also register and pay privately.
    /// </summary>
    public static Customer? SelectPrivateCustomerByEmail(IEnumerable<Customer> customersWithEmail) =>
        customersWithEmail.FirstOrDefault(c => string.IsNullOrWhiteSpace(c.VatNumber));

    /// <summary>Builds a new PowerOffice customer from the invoice payer.</summary>
    public static Customer CreateCustomer(InvoiceInfo info) =>
        CreateCustomer(CustomerDetails.FromInvoice(info));

    /// <summary>
    ///     Builds a new PowerOffice customer. An organization gets no first/last name
    ///     split, and EHF delivery when requested; a person gets PDF by email.
    /// </summary>
    public static Customer CreateCustomer(CustomerDetails details)
    {
        var customer = new Customer { VatNumber = details.VatNumber };
        Apply(customer, details);
        return customer;
    }

    /// <summary>The PowerOffice customer as Eventuras compares it with a payer.</summary>
    public static CustomerDetails ToDetails(Customer customer) =>
        new(
            customer.Name ?? "",
            NullIfEmpty(customer.InvoiceEmailAddress) ?? NullIfEmpty(customer.EmailAddress),
            NormalizeVatNumber(customer.VatNumber),
            new CustomerAddress(
                NullIfEmpty(customer.MailAddress?.Address1),
                NullIfEmpty(customer.MailAddress?.ZipCode),
                NullIfEmpty(customer.MailAddress?.City),
                NullIfEmpty(customer.MailAddress?.CountryCode)),
            customer.InvoiceDeliveryType switch
            {
                InvoiceDeliveryType.EHF => InvoiceDelivery.Ehf,
                InvoiceDeliveryType.PdfByEmail or InvoiceDeliveryType.None or null => InvoiceDelivery.Email,
                _ => InvoiceDelivery.Other
            });

    /// <summary>Writes the details onto the customer. The organization number is left as it is.</summary>
    public static void Apply(Customer customer, CustomerDetails details)
    {
        customer.Name = details.Name;
        customer.EmailAddress = details.Email;
        customer.InvoiceEmailAddress = details.Email;

        customer.MailAddress ??= new Address();
        customer.MailAddress.Address1 = details.Address.Line1;
        customer.MailAddress.ZipCode = details.Address.ZipCode;
        customer.MailAddress.City = details.Address.City;
        customer.MailAddress.CountryCode = details.Address.CountryCode;

        customer.InvoiceDeliveryType = details.Delivery switch
        {
            InvoiceDelivery.Ehf => InvoiceDeliveryType.EHF,
            InvoiceDelivery.Email => InvoiceDeliveryType.PdfByEmail,
            _ => customer.InvoiceDeliveryType
        };

        if (details.IsOrganization)
        {
            return;
        }

        var parts = details.Name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        customer.FirstName = parts.Length > 0 ? parts[0] : null;
        customer.LastName = parts.Length > 1 ? string.Join(' ', parts[1..]) : null;
    }

    // PowerOffice Go v3 rejects empty strings in optional fields with a validation error.
    internal static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
