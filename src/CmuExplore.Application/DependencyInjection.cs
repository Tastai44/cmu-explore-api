using CmuExplore.Application.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CmuExplore.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use-case services.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IUserService, UserService>();
        return services;
    }
}
