using Eventuras.Services.Auth;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.EventCollections;
using Eventuras.Services.Events;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Notifications;
using Eventuras.Services.Orders;
using Eventuras.Services.Organizations;
using Eventuras.Services.Privacy;
using Eventuras.Services.Registrations;
using Eventuras.Services.Search;
using Eventuras.Services.Users;
using Eventuras.Services.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Eventuras.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCoreServices(this IServiceCollection services)
    {
        services.AddScoped<IUserAccessControlService, UserAccessControlService>();
        services.AddScoped<IProductsService, ProductsService>();
        services.AddRegistrationServices();
        services.AddNotificationServices();
        services.AddOrganizationServices();
        services.AddUserServices();
        services.AddAuthServices();
        services.AddEventServices();
        services.AddEventCollectionServices();
        services.AddOrderServices();
        services.AddInvoicingServices();
        services.AddBusinessEventServices();
        services.AddPrivacyServices();
        services.AddSearchServices();
        services.AddViewServices();
        return services;
    }
}
