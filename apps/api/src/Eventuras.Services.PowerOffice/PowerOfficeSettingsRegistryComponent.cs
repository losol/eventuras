using System;
using Eventuras.Services.Organizations.Settings;

namespace Eventuras.Services.PowerOffice;

public class PowerOfficeSettingsRegistryComponent : IOrganizationSettingsRegistryComponent
{
    public void RegisterSettings(IOrganizationSettingsRegistry registry)
    {
        registry
            .RegisterSetting(PowerOfficeConstants.EnvironmentKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.EnvironmentDescription,
                OrganizationSettingType.String,
                allowedValues: Enum.GetNames<PowerOfficeEnvironment>());

        registry
            .RegisterSetting(PowerOfficeConstants.ApplicationKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.ApplicationKeyDescription,
                OrganizationSettingType.String,
                OrganizationSettingSensitivity.Secret);

        registry
            .RegisterSetting(PowerOfficeConstants.ClientKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.ClientKeyDescription,
                OrganizationSettingType.String,
                OrganizationSettingSensitivity.Secret);

        registry
            .RegisterSetting(PowerOfficeConstants.SubscriptionKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.SubscriptionKeyDescription,
                OrganizationSettingType.String,
                OrganizationSettingSensitivity.Secret);

        registry
            .RegisterSetting(PowerOfficeConstants.DefaultSalesAccountKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.DefaultSalesAccountDescription,
                OrganizationSettingType.Number);

        registry
            .RegisterSetting(PowerOfficeConstants.CreateProjectsKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.CreateProjectsDescription,
                OrganizationSettingType.Boolean,
                allowedValues: ["true", "false"]);

        registry
            .RegisterSetting(PowerOfficeConstants.SendInvoicesKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.SendInvoicesDescription,
                OrganizationSettingType.Boolean,
                allowedValues: ["true", "false"]);

        registry
            .RegisterSetting(PowerOfficeConstants.ReadCustomerLedgerKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.ReadCustomerLedgerDescription,
                OrganizationSettingType.Boolean,
                allowedValues: ["true", "false"]);

        registry
            .RegisterSetting(PowerOfficeConstants.ProjectCodePrefixKey,
                PowerOfficeConstants.SectionName,
                PowerOfficeConstants.ProjectCodePrefixDescription,
                OrganizationSettingType.String);
    }
}
