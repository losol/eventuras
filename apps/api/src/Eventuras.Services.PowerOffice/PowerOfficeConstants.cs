namespace Eventuras.Services.PowerOffice;

internal static class PowerOfficeConstants
{
    internal const string SectionName = "PowerOffice";
    internal const string ApplicationKey = "POWER_OFFICE_APP_KEY";
    internal const string ApplicationKeyDescription = "PowerOffice Application key";
    internal const string ClientKey = "POWER_OFFICE_CLIENT_KEY";
    internal const string ClientKeyDescription = "PowerOffice Client key";
    internal const string SubscriptionKey = "POWER_OFFICE_SUBSCRIPTION_KEY";
    internal const string SubscriptionKeyDescription =
        "PowerOffice Go API v2 subscription key (Ocp-Apim-Subscription-Key), from the PowerOffice developer portal";
    internal const string EnvironmentKey = "POWER_OFFICE_ENVIRONMENT";
    internal const string EnvironmentDescription =
        "PowerOffice environment the keys belong to: Production or Demo. Required; keys only work in their own environment.";
    internal const string DefaultSalesAccountKey = "POWER_OFFICE_DEFAULT_SALES_ACCOUNT";
    internal const string DefaultSalesAccountDescription =
        "Fallback sales account (kontokode) used when a product is first created in PowerOffice and the product itself has no sales account set. Falls back to 3100 if unset or invalid.";
    internal const int FallbackSalesAccount = 3100;
    internal const string CreateProjectsKey = "POWER_OFFICE_CREATE_PROJECTS";
    internal const string CreateProjectsDescription =
        "Create a PowerOffice project for an event without a project code when it is first invoiced, and save the code on the event. Needs the Project_Full role in PowerOffice. Off by default.";
    internal const string SendInvoicesKey = "POWER_OFFICE_SEND_INVOICES";
    internal const string SendInvoicesDescription =
        "Send invoices to the customer directly when invoicing from Eventuras, by email or EHF as the payment method says. Needs the invoice sending privilege in PowerOffice. Off creates drafts to approve and send in PowerOffice.";
    internal const string ReadCustomerLedgerKey = "POWER_OFFICE_READ_CUSTOMER_LEDGER";
    internal const string ReadCustomerLedgerDescription =
        "Read the customer ledger to tell whether a settled invoice was paid, credited or written off. Needs customer ledger read access in PowerOffice. Off reports such invoices as settled.";
    internal const string ProjectCodePrefixKey = "POWER_OFFICE_PROJECT_CODE_PREFIX";
    internal const string ProjectCodePrefixDescription =
        "Prefix for project codes created from events, followed by the event id. Defaults to EV-.";
}
