namespace CmuExplore.API.Infrastructure;

/// <summary>Browser access from the frontend's origins.</summary>
public static class CorsSetup
{
    /// <summary>
    /// Origins allowed to call the API from a browser: <c>Cors:AllowedOrigins</c> (environment variables
    /// <c>Cors__AllowedOrigins__0</c>, <c>__1</c> …). The default in appsettings.json is the Vite dev server,
    /// http://localhost:5173. The frontend sends a bearer token, not cookies, so credentials stay disallowed.
    /// </summary>
    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        return services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            // The SignalR browser client sends credentials by default. No cookies are used: auth is the bearer token.
            .AllowCredentials()
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));
    }
}
