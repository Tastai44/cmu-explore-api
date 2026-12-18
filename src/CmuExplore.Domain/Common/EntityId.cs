using System.Text.RegularExpressions;

namespace CmuExplore.Domain.Common;

/// <summary>
/// Record ids are strings: Supabase user UUIDs, seed ids like <c>seed-alice</c>, or the 20-character ids the frontend's
/// <c>newId()</c> makes. The server accepts a client-supplied id when it is well-formed and makes its own otherwise.
/// </summary>
public static partial class EntityId
{
    public const int MaxLength = 64;

    /// <summary>A new id in the same shape as the frontend's <c>newId()</c>: 20 lowercase hex characters.</summary>
    public static string New() => Guid.NewGuid().ToString("N")[..20];

    public static bool IsValid(string? id) => id is not null && IdPattern().IsMatch(id);

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex IdPattern();
}
