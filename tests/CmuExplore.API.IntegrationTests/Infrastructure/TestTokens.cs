using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CmuExplore.API.IntegrationTests.Infrastructure;

/// <summary>
/// Makes tokens the way Supabase does: RS256 or ES256 with a key published in the project's JWKS (here local keys that
/// the factory installs in place of the real JWKS endpoint), or HS256 with the legacy JWT secret.
/// </summary>
public static class TestTokens
{
    public const string SupabaseUrl = "https://test-project.supabase.co";
    public const string Issuer = SupabaseUrl + "/auth/v1";
    public const string Audience = "authenticated";
    public const string LegacySecret = "integration-tests-legacy-supabase-jwt-secret-0123456789";
    public const string DevSigningKey = "integration-tests-dev-token-signing-key-0123456789";

    private static readonly RsaSecurityKey JwksKey = new(RSA.Create(2048)) { KeyId = "test-jwks-key" };

    /// <summary>An ES256 (P-256) key, the kind new Supabase projects sign with.</summary>
    public static readonly ECDsaSecurityKey EcJwksKey = new(ECDsa.Create(ECCurve.NamedCurves.nistP256)) { KeyId = "test-jwks-ec-key" };

    /// <summary>What the factory serves instead of https://test-project.supabase.co/auth/v1/.well-known/jwks.json.</summary>
    public static OpenIdConnectConfiguration JwksConfiguration()
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(JwksKey);
        configuration.SigningKeys.Add(EcJwksKey);
        return configuration;
    }

    public static string Supabase(string userId, string? email, object? userMetadata = null, string issuer = Issuer,
        string audience = Audience, DateTime? expires = null, SecurityKey? key = null, string algorithm = SecurityAlgorithms.RsaSha256)
    {
        var claims = new List<Claim> { new("sub", userId), new("role", "authenticated") };
        if (email is not null)
            claims.Add(new Claim("email", email));
        if (userMetadata is not null)
            claims.Add(new Claim("user_metadata", JsonSerializer.Serialize(userMetadata), JsonClaimValueTypes.Json));

        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = expires is { } e && e < now ? e.AddHours(-1) : now,
            NotBefore = expires is { } e2 && e2 < now ? e2.AddHours(-1) : now,
            Expires = expires ?? now.AddMinutes(15),
            SigningCredentials = new SigningCredentials(key ?? JwksKey, algorithm),
        });
    }

    public static string Legacy(string userId, string email) =>
        Supabase(userId, email, key: new SymmetricSecurityKey(Encoding.UTF8.GetBytes(LegacySecret)),
            algorithm: SecurityAlgorithms.HmacSha256);
}
