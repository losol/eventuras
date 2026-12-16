#nullable enable
using System.Text.Json.Serialization;

namespace Eventuras.Services.PowerOffice;

/// <summary>How PowerOffice delivers an invoice (v2 <c>InvoiceDeliveryType</c>).</summary>
public enum PowerOfficeInvoiceDeliveryType
{
    PdfByEmail,
    Print,
    EHF,
    AvtaleGiro,
    External,
    Efaktura,
    Factoring
}

/// <summary>The fields Eventuras reads and writes on a v2 customer (<c>CustomerDto</c>/<c>CustomerPostDto</c>).</summary>
public sealed class PowerOfficeCustomer
{
    /// <summary>The contact id, used for PATCH. Assigned by PowerOffice.</summary>
    public long? Id { get; set; }

    /// <summary>The customer number shown in PowerOffice and used as ledger account.</summary>
    public long? Number { get; set; }

    public string? Name { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool? IsPerson { get; set; }
    public bool? IsArchived { get; set; }
    public string? EmailAddress { get; set; }
    public string? InvoiceEmailAddress { get; set; }
    public string? OrganizationNumber { get; set; }
    public PowerOfficeAddress? MailAddress { get; set; }
    public PowerOfficeInvoiceDeliveryType? InvoiceDeliveryType { get; set; }
}

public sealed class PowerOfficeAddress
{
    public string? AddressLine1 { get; set; }
    public string? ZipCode { get; set; }
    public string? City { get; set; }
    public string? CountryCode { get; set; }
}

/// <summary>One RFC 6902 operation, as v2 PATCH endpoints take them.</summary>
public sealed record PowerOfficePatchOperation(
    [property: JsonPropertyName("op")] string Op,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("value")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    object? Value)
{
    public static PowerOfficePatchOperation Replace(string path, object? value) => new("replace", path, value);
}
