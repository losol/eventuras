using Eventuras.Services.Invoicing;
using Eventuras.Services.Organizations.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Eventuras.Services.PowerOffice;

public static class PowerOfficeServiceCollectionExtensions
{
    public static IServiceCollection AddPowerOffice(this IServiceCollection services)
    {
        services.AddHttpClient(PowerOfficeClient.HttpClientName);
        services.AddSingleton<PowerOfficeTokenCache>();
        services.AddScoped<IInvoicingProvider, PowerOfficeService>();
        services.AddSingleton<IOrganizationSettingsRegistryComponent, PowerOfficeSettingsRegistryComponent>();

        return services;
    }
}
