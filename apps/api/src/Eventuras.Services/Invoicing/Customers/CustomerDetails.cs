#nullable enable

using System.Linq;
using Eventuras.Domain;

namespace Eventuras.Services.Invoicing.Customers;

/// <summary>How invoices reach the customer.</summary>
public enum InvoiceDelivery
{
    Email,
    Ehf,

    /// <summary>Another channel in the accounting system, such as print.</summary>
    Other
}

/// <summary>A customer field that can differ between Eventuras and an accounting system.</summary>
public enum CustomerField
{
    Name,
    Email,
    Address,
    Delivery
}

public sealed record CustomerAddress(string? Line1, string? ZipCode, string? City, string? CountryCode)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Line1) && string.IsNullOrWhiteSpace(ZipCode) &&
        string.IsNullOrWhiteSpace(City);
}

/// <summary>
///     A customer as one side sees it: the payer on an invoice in Eventuras, or the
///     customer card in an accounting system.
/// </summary>
public sealed record CustomerDetails(
    string Name,
    string? Email,
    string? VatNumber,
    CustomerAddress Address,
    InvoiceDelivery Delivery)
{
    public bool IsOrganization => VatNumber != null;

    /// <summary>The invoice's payer, with the organization number reduced to digits.</summary>
    public static CustomerDetails FromInvoice(InvoiceInfo info)
    {
        if (string.IsNullOrWhiteSpace(info.CustomerName))
        {
            throw new InvoicingException($"Order {info.OrderId} has no customer name.");
        }

        var vatNumber = NormalizeVatNumber(info.CustomerVatNumber);
        return new CustomerDetails(
            info.CustomerName.Trim(),
            NullIfEmpty(info.CustomerEmail),
            vatNumber,
            new CustomerAddress(
                NullIfEmpty(info.CustomerAddress),
                NullIfEmpty(info.CustomerZip),
                NullIfEmpty(info.CustomerCity),
                NullIfEmpty(info.CustomerCountry)),
            vatNumber != null && info.PaymentMethod == PaymentMethod.PaymentProvider.PowerOfficeEHFInvoice
                ? InvoiceDelivery.Ehf
                : InvoiceDelivery.Email);
    }

    /// <summary>Keeps only the digits, so "NO 974 760 673 MVA" becomes "974760673".</summary>
    public static string? NormalizeVatNumber(string? vatNumber)
    {
        if (string.IsNullOrWhiteSpace(vatNumber))
        {
            return null;
        }

        var digits = new string(vatNumber.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    public static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
