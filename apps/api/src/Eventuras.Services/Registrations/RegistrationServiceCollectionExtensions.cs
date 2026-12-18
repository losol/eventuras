using Eventuras.Services.Registrations.ExportService;
using Eventuras.Services.Registrations.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace Eventuras.Services.Registrations;

internal static class RegistrationServiceCollectionExtensions
{
    public static IServiceCollection AddRegistrationServices(this IServiceCollection services)
    {
        services.AddTransient<IRegistrationRetrievalService, RegistrationRetrievalService>();
        services.AddTransient<IRegistrationExportService, RegistrationExportService>();
        services.AddTransient<IRegistrationAccessControlService, RegistrationAccessControlService>();
        services.AddScoped<IEventPaymentMethodService, EventPaymentMethodService>();
        services.AddTransient<IRegistrationManagementService, RegistrationManagementService>();

        // Renderer is stateless; reuse one instance (and its registered-type cache) -> singleton.
        services.AddSingleton<RegistrationEmailRenderer>();
        services.AddTransient<IRegistrationNotificationService, RegistrationNotificationService>();
        return services;
    }
}
