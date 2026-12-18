using CmuExplore.API.Authentication;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.Controllers;

/// <summary>
/// Local sign-in without Supabase, for the demo accounts. Exists only when ASPNETCORE_ENVIRONMENT=Development.
/// </summary>
[ApiController]
[DevelopmentOnly]
[AllowAnonymous]
[Route("api/dev/token")]
[Produces("application/json")]
public sealed class DevTokenController(IApplicationDbContext db, DevTokenIssuer issuer) : ControllerBase
{
    /// <summary>Signs a short-lived bearer token for an existing account (e.g. a seeded one: alice@example.com).</summary>
    [HttpPost]
    [ProducesResponseType<DevTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<DevTokenResponse> Create(DevTokenRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        var user = await db.Users.AsNoTracking().Where(u => u.Email == email)
            .Select(u => new { u.Id, u.Email })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Account", email);

        var (token, expiresAt) = issuer.Issue(user.Id, user.Email);
        return new DevTokenResponse(token, "bearer", (int)(expiresAt - DateTime.UtcNow).TotalSeconds,
            new DevTokenUser(user.Id, user.Email));
    }
}

public sealed record DevTokenRequest(string? Email);

/// <summary>Shaped like a Supabase session: <c>access_token</c> becomes <c>accessToken</c>.</summary>
public sealed record DevTokenResponse(string AccessToken, string TokenType, int ExpiresIn, DevTokenUser User);

public sealed record DevTokenUser(string Uid, string Email);
