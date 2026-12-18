using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CmuExplore.API.Authentication;

public static class AuthenticationSetup
{
    /// <summary>
    /// Bearer-token authentication. Accepts Supabase access tokens (signing keys from Supabase's JWKS endpoint, plus
    /// the legacy HS256 secret when set) and, in Development only, tokens from <c>POST /api/dev/token</c>.
    /// Every endpoint requires a signed-in user unless it is marked <c>[AllowAnonymous]</c>.
    /// </summary>
    public static IServiceCollection AddCmuExploreAuthentication(this IServiceCollection services,
        IConfiguration configuration, IWebHostEnvironment environment)
    {
        var supabase = configuration.GetSection(SupabaseAuthOptions.SectionName).Get<SupabaseAuthOptions>() ?? new();
        var devToken = configuration.GetSection(DevTokenOptions.SectionName).Get<DevTokenOptions>() ?? new();
        var devTokensEnabled = environment.IsDevelopment();

        if (!supabase.IsConfigured && !devTokensEnabled)
            throw new InvalidOperationException(
                $"{SupabaseAuthOptions.SectionName}:Url is not configured. Set Auth__Supabase__Url to the Supabase project URL.");
        if (devTokensEnabled && Encoding.UTF8.GetByteCount(devToken.SigningKey) < DevTokenOptions.MinSigningKeyBytes)
            throw new InvalidOperationException(
                $"{DevTokenOptions.SectionName}:SigningKey must be at least {DevTokenOptions.MinSigningKeyBytes} bytes in Development.");

        services.Configure<SupabaseAuthOptions>(configuration.GetSection(SupabaseAuthOptions.SectionName));
        services.Configure<DevTokenOptions>(configuration.GetSection(DevTokenOptions.SectionName));

        var issuers = new List<string>();
        var keys = new List<SecurityKey>();
        if (supabase.IsConfigured)
        {
            issuers.Add(supabase.Issuer);
            if (!string.IsNullOrWhiteSpace(supabase.JwtSecret))
                keys.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(supabase.JwtSecret)) { KeyId = "supabase-legacy" });
        }
        if (devTokensEnabled)
        {
            issuers.Add(DevTokenOptions.Issuer);
            keys.Add(DevTokenIssuer.CreateKey(devToken.SigningKey));
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false; // keep "sub", "email" and "user_metadata" as they are
                options.Events = new JwtBearerEvents
                {
                    // Browsers can't set headers on WebSockets: the SignalR client sends the token in the query string.
                    OnMessageReceived = context =>
                    {
                        if (context.HttpContext.Request.Path.StartsWithSegments(Realtime.ChangesHub.Path) &&
                            context.Request.Query["access_token"] is { Count: > 0 } token)
                            context.Token = token;
                        return Task.CompletedTask;
                    },
                };
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuers = issuers,
                    ValidAudience = supabase.Audience,
                    IssuerSigningKeys = keys,
                    ValidateIssuerSigningKey = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                };

                if (supabase.IsConfigured)
                {
                    options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                        supabase.JwksUrl, new SupabaseJwksRetriever(supabase.Issuer),
                        new HttpDocumentRetriever { RequireHttps = supabase.JwksUrl.StartsWith("https://", StringComparison.Ordinal) });
                }
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthorizationPolicies.Admin, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new AdminRequirement()));

        services.AddScoped<IAuthorizationHandler, AdminRequirementHandler>();
        services.AddHttpContextAccessor();
        services.AddScoped<Application.Common.Interfaces.ICurrentUser, HttpContextCurrentUser>();
        services.AddSingleton<DevTokenIssuer>();

        return services;
    }
}
