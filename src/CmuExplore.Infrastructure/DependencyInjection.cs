using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Infrastructure.Persistence;
using CmuExplore.Infrastructure.Persistence.Seed;
using CmuExplore.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

        services.TryAddSingleton<IChangePublisher, NullChangePublisher>();
        services.AddScoped<ChangePublishingInterceptor>();
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                npgsql.EnableRetryOnFailure();
                // Aggregates load several child collections; split queries avoid a cartesian join.
                npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            })
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<ChangePublishingInterceptor>()));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>("database", tags: [HealthCheckTag]);

        services.TryAddSingleton(TimeProvider.System);

        // Relative storage paths are under the content root (the project folder with dotnet run, /app in Docker).
        var localPath = configuration[$"{StorageOptions.SectionName}:LocalPath"] is { Length: > 0 } configured ? configured : new StorageOptions().LocalPath;
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new StorageOptions
        {
            LocalPath = Path.GetFullPath(Path.Combine(configuration["contentRoot"] ?? AppContext.BaseDirectory, localPath)),
        }));
        services.AddSingleton<Application.Files.IFileStorage, LocalDiskFileStorage>();
        services.AddScoped<DevelopmentSeeder>();

        return services;
    }
}
