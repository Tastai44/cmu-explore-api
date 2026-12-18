using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CmuExplore.API.Authentication;

/// <summary>
/// Signs short-lived tokens shaped like Supabase's (<c>sub</c>, <c>email</c>, <c>aud: authenticated</c>) for local
/// sign-in without Supabase. Only Development accepts them: the key and issuer are trusted nowhere else.
/// </summary>
public sealed class DevTokenIssuer(IOptions<DevTokenOptions> options, IOptions<SupabaseAuthOptions> supabase, TimeProvider clock)
{
    public static SymmetricSecurityKey CreateKey(string signingKey) =>
        new(Encoding.UTF8.GetBytes(signingKey)) { KeyId = "dev" };

    public (string Token, DateTime ExpiresAtUtc) Issue(string userId, string email)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(options.Value.LifetimeMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = DevTokenOptions.Issuer,
            Audience = supabase.Value.Audience,
            Subject = new ClaimsIdentity([new Claim("sub", userId), new Claim("email", email)]),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(CreateKey(options.Value.SigningKey), SecurityAlgorithms.HmacSha256),
        });
        return (token, expires);
    }
}
