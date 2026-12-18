using System.Net.Http.Headers;
using CmuExplore.Infrastructure;
using CmuExplore.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Testcontainers.PostgreSql;

namespace CmuExplore.API.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the API against a throwaway PostgreSQL container, applies the real migrations and loads the development
/// seed, as a fresh local database would. Requires Docker to be running. Tests that add data use unique ids
/// (<see cref="TestData"/>) and leave the seed rows alone. Supabase's JWKS endpoint is replaced by a local key
/// (<see cref="TestTokens"/>).
/// </summary>
public sealed class PostgresApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .WithDatabase("cmu_explore_tests")
        .Build();

    public string ConnectionString => _postgres.GetConnectionString();

    /// <summary>A throwaway image folder for this test run.</summary>
    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), "cmu-explore-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{DependencyInjection.ConnectionStringName}", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedOnStartup", "true");
        builder.UseSetting("Auth:Supabase:Url", TestTokens.SupabaseUrl);
        builder.UseSetting("Auth:Supabase:JwtSecret", TestTokens.LegacySecret);
        builder.UseSetting("Auth:DevToken:SigningKey", TestTokens.DevSigningKey);
        builder.UseSetting("Storage:LocalPath", StoragePath);

        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(TestTokens.JwksConfiguration()));
            services.AddControllers().AddApplicationPart(typeof(TestProbeController).Assembly);
        });
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _ = Services; // Build the host now so migrations and the seed run before any test.
    }

    /// <summary>A client that sends a Supabase-style token for <paramref name="userId"/>.</summary>
    public HttpClient CreateClientFor(string userId, string? email = null, object? userMetadata = null) =>
        WithToken(CreateClient(), TestTokens.Supabase(userId, email ?? $"{userId}@example.com", userMetadata));

    public static HttpClient WithToken(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>A new context on the test database (dispose it). Nothing is tracked from other contexts.</summary>
    public ApplicationDbContext CreateDbContext() =>
        new(Services.CreateScope().ServiceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(StoragePath))
            Directory.Delete(StoragePath, recursive: true);
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresApiFactory>
{
    public const string Name = "PostgreSQL";
}
