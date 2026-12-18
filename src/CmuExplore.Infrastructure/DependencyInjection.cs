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
        AddFileStorage(services, configuration);
        services.AddScoped<DevelopmentSeeder>();

        return services;
    }

    /// <summary>
    /// <c>Storage:Provider</c>: <c>Local</c> (default; a folder, a Docker volume in compose) or <c>S3</c> (an S3-compatible
    /// bucket such as Supabase Storage, settings in <c>Storage:S3</c>). Missing S3 settings stop the app at startup.
    /// </summary>
    private static void AddFileStorage(IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration[$"{StorageOptions.SectionName}:Provider"];
        if (string.IsNullOrWhiteSpace(provider) || provider.Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Application.Files.IFileStorage, LocalDiskFileStorage>();
            return;
        }
        if (!provider.Equals("S3", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Storage:Provider must be Local or S3, not '{provider}'.");

        var section = configuration.GetSection(S3StorageOptions.SectionName);
        var s3 = new S3StorageOptions
        {
            ServiceUrl = section["ServiceUrl"] ?? "",
            Region = section["Region"] ?? "",
            Bucket = section["Bucket"] ?? "",
            AccessKeyId = section["AccessKeyId"] ?? "",
            SecretAccessKey = section["SecretAccessKey"] ?? "",
        };
        if (s3.Missing() is { Count: > 0 } missing)
            throw new InvalidOperationException($"Storage:Provider is S3 but these settings are empty: {string.Join(", ", missing)}.");

        services.AddSingleton(s3);
        services.AddSingleton<Amazon.S3.IAmazonS3>(_ =>
            new Amazon.S3.AmazonS3Client(new Amazon.Runtime.BasicAWSCredentials(s3.AccessKeyId, s3.SecretAccessKey), s3.ClientConfig()));
        services.AddSingleton<Application.Files.IFileStorage, S3FileStorage>();
    }
}
