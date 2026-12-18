using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CmuExplore.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use-case services. Resource services are added here as each phase builds them.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
