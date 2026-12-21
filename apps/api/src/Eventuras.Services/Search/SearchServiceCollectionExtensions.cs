using Microsoft.Extensions.DependencyInjection;

namespace Eventuras.Services.Search;

public static class SearchServiceCollectionExtensions
{
    public static IServiceCollection AddSearchServices(this IServiceCollection services)
    {
        services.AddScoped<IGlobalSearchService, GlobalSearchService>();
        return services;
    }
}
