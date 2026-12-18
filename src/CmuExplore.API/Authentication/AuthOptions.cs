namespace CmuExplore.API.Authentication;

/// <summary>Supabase, the sign-in provider (BACKEND_PLAN.md §5). Section <c>Auth:Supabase</c>.</summary>
public sealed class SupabaseAuthOptions
{
    public const string SectionName = "Auth:Supabase";

    /// <summary>The project URL, e.g. https://abcd.supabase.co. Required outside Development.</summary>
    public string Url { get; set; } = "";

    /// <summary>The legacy HS256 JWT secret, for projects that still sign tokens with it. Optional.</summary>
    public string JwtSecret { get; set; } = "";

    /// <summary>Supabase access tokens carry <c>aud: "authenticated"</c>.</summary>
    public string Audience { get; set; } = "authenticated";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Url);

    public string Issuer => $"{Url.TrimEnd('/')}/auth/v1";

    public string JwksUrl => $"{Issuer}/.well-known/jwks.json";
}

/// <summary>The development-only <c>POST /api/dev/token</c> sign-in. Section <c>Auth:DevToken</c>.</summary>
public sealed class DevTokenOptions
{
    public const string SectionName = "Auth:DevToken";
    public const string Issuer = "cmu-explore-dev";
    public const int MinSigningKeyBytes = 32;

    /// <summary>HMAC key for dev tokens. Development only; never set it anywhere else.</summary>
    public string SigningKey { get; set; } = "";

    public int LifetimeMinutes { get; set; } = 60;
}
