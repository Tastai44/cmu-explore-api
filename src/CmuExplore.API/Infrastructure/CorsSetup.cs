namespace CmuExplore.API.Infrastructure;

/// <summary>Browser access from the frontend's origins.</summary>
public static class CorsSetup
{
    /// <summary>
    /// Origins allowed to call the API from a browser: <c>Cors:AllowedOrigins</c> (environment variables
    /// <c>Cors__AllowedOrigins__0</c>, <c>__1</c> …). The default in appsettings.json is the Vite dev server,
    /// http://localhost:5173. Auth is a bearer token, not cookies; credentials are allowed only because the SignalR
    /// browser client sends them.
    /// </summary>
    /// <summary>True when every allowed origin is a localhost one (the default), i.e. the deployed frontend is missing.</summary>
    public static bool OnlyLocalOrigins(IConfiguration configuration) =>
        (configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? []).All(origin =>
            Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback);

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
