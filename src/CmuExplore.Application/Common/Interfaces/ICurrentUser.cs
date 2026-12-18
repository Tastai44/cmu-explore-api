using CmuExplore.Application.Common.Exceptions;

namespace CmuExplore.Application.Common.Interfaces;

/// <summary>
/// The signed-in caller, from the validated bearer token. The user id is the token's <c>sub</c>; never take a user id
/// from the request body or query instead.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The token's <c>sub</c>, or null for an anonymous request.</summary>
    string? UserId { get; }
    string? Email { get; }
    /// <summary>Names from the sign-in provider (Supabase <c>user_metadata</c>), used when the profile is first made.</summary>
    string? FullName { get; }
    string? FirstName { get; }
    string? LastName { get; }
}

public static class CurrentUserExtensions
{
    /// <summary>The caller's id; 401 when the request isn't signed in.</summary>
    public static string RequireUserId(this ICurrentUser currentUser) =>
        currentUser.UserId ?? throw new UnauthorizedException("Sign in to do this.");
}
