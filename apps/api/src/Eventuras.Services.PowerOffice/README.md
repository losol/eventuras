# PowerOffice Integration

This service integrates with the PowerOffice Go **v2** REST API for invoicing. It uses its own small typed client
(`PowerOfficeClient`), not the v1 `PowerOfficeGoSdk`.

## Features

- **Email Invoicing**: Send invoices via email through PowerOffice
- **EHF Invoicing**: Send electronic invoices (EHF) through PowerOffice
- **Customer Management**: Automatically create or update customers in PowerOffice
- **Product Management**: Automatically create products in PowerOffice if they don't exist

## Configuration

### Feature Flag

Enable PowerOffice in `appsettings.json`:

```json
{
  "FeatureManagement": {
    "UsePowerOffice": true
  }
}
```

### Environment

The organization setting `POWER_OFFICE_ENVIRONMENT` selects the PowerOffice environment the organization's keys belong to. It is required: invoicing stops with an error until it is set to `Production` or `Demo`.

| Environment  | Token URL                                         | API base                                 |
| ------------ | ------------------------------------------------- | ---------------------------------------- |
| `Production` | `https://goapi.poweroffice.net/OAuth/Token`       | `https://goapi.poweroffice.net/v2`       |
| `Demo`       | `https://goapi.poweroffice.net/Demo/OAuth/Token`  | `https://goapi.poweroffice.net/Demo/v2`  |

Demo and production keys can't be mixed. Any other value stops invoicing with an error rather than sending the keys to the wrong environment. `PowerOffice:Mode` and `PowerOffice:TokenStoreName` from the v1 SDK are no longer read.

### Organization Settings

PowerOffice settings are configured per organization through the organization settings interface:

| Setting Name                         | Type   | Description                                                                                                            |
| ------------------------------------ | ------ | ---------------------------------------------------------------------------------------------------------------------- |
| `POWER_OFFICE_ENVIRONMENT`           | String | `Production` or `Demo` (required): the environment the keys below belong to                                            |
| `POWER_OFFICE_APP_KEY`               | String | PowerOffice Application Key                                                                                            |
| `POWER_OFFICE_CLIENT_KEY`            | String | PowerOffice Client Key                                                                                                 |
| `POWER_OFFICE_SUBSCRIPTION_KEY`      | String | Product subscription key for the v2 API (sent as `Ocp-Apim-Subscription-Key`), from the PowerOffice developer portal   |
| `POWER_OFFICE_DEFAULT_SALES_ACCOUNT` | Number | Fallback sales account (kontokode) assigned when a product is first created in PowerOffice and the product has no sales account of its own. Defaults to `3100` if unset or invalid. |
| `POWER_OFFICE_READ_CUSTOMER_LEDGER` | Boolean | Read the customer ledger (`Customerledger/EntriesByMatchId`) to tell whether a settled invoice was paid, credited or written off. Needs customer ledger read access. Off (default): such invoices are reported as `Settled`, and the ledger is never called. |

**Note**: These settings are stored securely in the database per organization, not in configuration files. The three keys are secrets: the admin pages show whether they are set and let you replace them, never their values.

The application key and client key are the OAuth client id and secret (client credentials grant). The application key must
have v2 access in the environment you call. Tokens last 20 minutes and are cached per client until a minute before they expire.

## Usage

### Supported Payment Methods

The service handles invoices for the following payment methods:

- `PaymentProvider.PowerOfficeEmailInvoice` — PDF invoice sent via email
- `PaymentProvider.PowerOfficeEHFInvoice` — Electronic invoice (EHF)

### Invoice Creation Flow

1. **Customer Lookup/Creation**
   - Customers are looked up with v2's server-side filters (`organizationNumbers`, `emailAddresses`), not by listing all customers
   - Organization payers (with an organization number) are matched on the organization number only, after stripping everything but digits (`NO 974 760 673 MVA` → `974760673`). There is no email fallback, so an organization invoice never lands on the participant's private customer.
   - Private payers (no organization number) are matched on email (general or invoice email), skipping organization customers that share the email (a contact person who also pays privately). Active customers are preferred over archived ones.
   - Creates a new customer if none matched. Organizations are companies with the organization name and EHF delivery when `PowerOfficeEHFInvoice` is chosen; persons get `IsPerson`, first and last name, and PDF by email. A one-word name is created as a company, since v2 requires both names for a person. A mail address is only sent with zip code and city, which v2 requires.
   - Changes to an existing customer are sent as JSON Patch on the differing fields only. The customer is identified by its customer number. The matching and mapping rules live in `PowerOfficeCustomerMapper`.

2. **Product Creation**
   - Creates products in PowerOffice if they don't exist (matched by product code, archived products included)
   - New products are assigned the product's own sales account when set; otherwise the `POWER_OFFICE_DEFAULT_SALES_ACCOUNT` setting, falling back to `3100` if it is missing or invalid
   - Products that already exist in PowerOffice are left unchanged — the sales account on existing PowerOffice products is never overwritten, so changing a product's sales account in Eventuras does not propagate to a product already created in PowerOffice

3. **Invoice Generation**
   - v2 has no writable outgoing invoices. The draft is a sales order, created with its lines in one call to `SalesOrders/Complete` with status `Draft`
   - The order id (a GUID) is returned as the invoice id. Eventuras' order ids go in `ContractNo`, the payer's reference in `CustomerReference`

### EHF Requirements

For EHF invoicing to work:

- Organization must be registered for EHF with PowerOffice
- Customer must have a valid Norwegian organization number
- Customer's organization must be registered for EHF reception

If EHF requirements are not met, PowerOffice will return a validation error that is forwarded to the user.

## Error Handling

### InvoicingException

Failed v2 calls throw `PowerOfficeApiException` (an `InvoicingException`) with PowerOffice's own error text. Requests that
PowerOffice throttles (429, or 503 on create endpoints) are retried after at least one second, up to four attempts. PowerOffice
allows 10 requests per second per subscription key.

**Example error messages:**

- _"PowerOffice POST SalesOrders/Complete failed with 400 BadRequest: …"_
- _"PowerOffice credentials not configured for this organization. Please configure POWER_OFFICE_APP_KEY, POWER_OFFICE_CLIENT_KEY and POWER_OFFICE_SUBSCRIPTION_KEY in organization settings."_

**HTTP Response**: `400 Bad Request`

## Development

### Running Tests

Unit tests run the client, customer store and service against a fake `HttpMessageHandler`. `PowerOfficeDemoTests` run
against the PowerOffice demo client and are skipped unless `PowerOffice__ApplicationKey`, `PowerOffice__ClientKey` and
`PowerOffice__SubscriptionKey` are set in the environment. They leave test customers and draft sales orders behind.

```bash
dotnet test --project tests/Eventuras.WebApi.Tests -- --filter-class "*PowerOffice*"
```

v2 reads come from a replica, so a customer created or changed a moment ago may not be found by the next lookup.
PowerOffice advises waiting 1–2 seconds after a write.

### Debugging

The service logs important events at different levels:

- **Information**: Customer creation, API usage, successful operations
- **Warning**: EHF validation failures, missing configurations, invalid setting values
- **Error**: API failures, exception details

## Architecture

### Service Dependencies

- `IOrganizationSettingsAccessorService` — Retrieves organization-specific settings from database

### Configuration Priority

PowerOffice credentials are **only** loaded from organization settings. There is no fallback to global configuration files.

## Security Notes

⚠️ **Best Practice**: PowerOffice credentials are stored securely per organization in the database. This approach:

- Prevents credentials from being committed to source control
- Allows different organizations to use different PowerOffice accounts
- Provides better security and isolation
- Ensures credentials are managed through the organization settings interface

## Related Documentation

- [PowerOffice Go API v2 documentation](https://developer.poweroffice.net/)
- [v2 OpenAPI reference](https://swagger.poweroffice.net/)
- [EHF Documentation](https://www.anskaffelser.no/electronic-invoicing/about-ehf)
- Organization Settings: see `Eventuras.Services.Organizations.Settings`

## Support

For issues related to PowerOffice integration:

1. Check organization settings are correctly configured
2. Verify feature flag is enabled
3. Review application logs for detailed error messages
4. Contact PowerOffice support for API-related issues
