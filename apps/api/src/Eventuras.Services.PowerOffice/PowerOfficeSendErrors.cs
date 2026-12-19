#nullable enable

using System;

namespace Eventuras.Services.PowerOffice;

/// <summary>Known reasons PowerOffice gives for not sending an invoice.</summary>
public enum PowerOfficeSendError
{
    Unknown,
    InvalidEmail,
    MissingOrganizationNumber,
    EhfReceiverUnavailable
}

/// <summary>Turns PowerOffice's send errors into known reasons, so raw text stays out of the audit log.</summary>
public static class PowerOfficeSendErrors
{
    public static PowerOfficeSendError Classify(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return PowerOfficeSendError.Unknown;
        }

        if (Has(reason, "EHF") && (Has(reason, "receiv") || Has(reason, "not registered") || Has(reason, "ELMA")))
        {
            return PowerOfficeSendError.EhfReceiverUnavailable;
        }

        if (Has(reason, "email") || Has(reason, "e-post"))
        {
            return PowerOfficeSendError.InvalidEmail;
        }

        if (Has(reason, "organization number") || Has(reason, "organisation number") ||
            Has(reason, "OrganizationNumber") || Has(reason, "organisasjonsnummer") || Has(reason, "org.nr"))
        {
            return PowerOfficeSendError.MissingOrganizationNumber;
        }

        return PowerOfficeSendError.Unknown;
    }

    public static string Describe(PowerOfficeSendError error) => error switch
    {
        PowerOfficeSendError.InvalidEmail => "The customer's email address was not accepted.",
        PowerOfficeSendError.MissingOrganizationNumber => "The customer's organization number is missing or invalid.",
        PowerOfficeSendError.EhfReceiverUnavailable => "The customer cannot receive EHF invoices.",
        _ => "PowerOffice did not say why."
    };

    private static bool Has(string text, string value) =>
        text.Contains(value, StringComparison.OrdinalIgnoreCase);
}
