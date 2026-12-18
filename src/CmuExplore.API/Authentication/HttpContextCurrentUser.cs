using System.Text.Json;
using CmuExplore.Application.Common.Interfaces;

namespace CmuExplore.API.Authentication;

/// <summary>The caller, read from the validated token's claims.</summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private readonly Lazy<Dictionary<string, string>> _metadata = new(() => ReadMetadata(accessor));

    private System.Security.Claims.ClaimsPrincipal? Principal =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public string? UserId => Principal?.FindFirst("sub")?.Value;
    public string? Email => Principal?.FindFirst("email")?.Value;
    public string? FullName => Metadata("full_name") ?? Metadata("name");
    public string? FirstName => Metadata("given_name");
    public string? LastName => Metadata("family_name");

    private string? Metadata(string key) => _metadata.Value.GetValueOrDefault(key);

    /// <summary>Supabase puts the provider's profile (Google name etc.) in a JSON <c>user_metadata</c> claim.</summary>
    private static Dictionary<string, string> ReadMetadata(IHttpContextAccessor accessor)
    {
        var json = accessor.HttpContext?.User.FindFirst("user_metadata")?.Value;
        var result = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(json))
            return result;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return result;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                    result[property.Name] = property.Value.GetString()!;
            }
        }
        catch (JsonException)
        {
            // Unreadable metadata: fall back to the email prefix for names.
        }
        return result;
    }
}
