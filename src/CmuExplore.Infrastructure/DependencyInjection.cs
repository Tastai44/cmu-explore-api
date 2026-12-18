using CmuExplore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CmuExplore.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Set with the <c>ConnectionStrings__CmuExploreDb</c> environment variable.</summary>
    public const string ConnectionStringName = "CmuExploreDb";

    /// <summary>Tag of the health checks that <c>GET /health</c> runs.</summary>
    public const string HealthCheckTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. Set ConnectionStrings__{ConnectionStringName}.");

        services.AddDbContext<ApplicationDbContext>(options => options
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                npgsql.EnableRetryOnFailure();
            })
            .UseSnakeCaseNamingConvention());

        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>("database", tags: [HealthCheckTag]);

        return services;
    }
}
