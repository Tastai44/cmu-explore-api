using CmuExplore.API.Authentication;
using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.Controllers;

/// <summary>
/// Local sign-in without Supabase, for the frontend's demo auth. Exists only when ASPNETCORE_ENVIRONMENT=Development.
/// </summary>
[ApiController]
[DevelopmentOnly]
[AllowAnonymous]
[Route("api/dev/token")]
[Produces("application/json")]
public sealed class DevTokenController(IApplicationDbContext db, DevTokenIssuer issuer) : ControllerBase
{
    /// <summary>
    /// Signs a short-lived bearer token for the account with this email (e.g. a seeded one: alice@example.com). For an
    /// email the server doesn't know, send the demo account's <c>uid</c> too: the token is for that id, and
    /// <c>PUT /api/users/me</c> then creates the profile, as after a Supabase sign-up.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<DevTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<DevTokenResponse> Create(DevTokenRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        var user = await db.Users.AsNoTracking().Where(u => u.Email == email)
            .Select(u => new { u.Id, u.Email })
            .SingleOrDefaultAsync(cancellationToken);

        string userId;
        if (user is not null)
        {
            userId = user.Id;
        }
        else if (string.IsNullOrWhiteSpace(request.Uid))
        {
            throw new NotFoundException("Account", email);
        }
        else
        {
            if (!EntityId.IsValid(request.Uid))
                throw QueryValidation.Invalid("uid", "uid is not a valid id.");
            var at = email.IndexOf('@');
            if (at <= 0 || at == email.Length - 1)
                throw QueryValidation.Invalid("email", "email is not a valid address.");
            if (await db.Users.AnyAsync(u => u.Id == request.Uid, cancellationToken))
                throw new ConflictException($"Account '{request.Uid}' already exists with another email.");
            userId = request.Uid;
        }

        var (token, expiresAt) = issuer.Issue(userId, email);
        return new DevTokenResponse(token, "bearer", (int)(expiresAt - DateTime.UtcNow).TotalSeconds, new DevTokenUser(userId, email));
    }
}

/// <param name="Uid">Only for an email the server doesn't know: the id the new account gets.</param>
public sealed record DevTokenRequest(string? Email, string? Uid = null);

/// <summary>Shaped like a Supabase session: <c>access_token</c> becomes <c>accessToken</c>.</summary>
public sealed record DevTokenResponse(string AccessToken, string TokenType, int ExpiresIn, DevTokenUser User);

public sealed record DevTokenUser(string Uid, string Email);
