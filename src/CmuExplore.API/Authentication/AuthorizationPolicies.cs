using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.Authentication;

public static class AuthorizationPolicies
{
    /// <summary>The caller's profile has <c>role = 'admin'</c> in the database (never taken from the token).</summary>
    public const string Admin = "Admin";
}

public sealed class AdminRequirement : IAuthorizationRequirement;

/// <summary>Checks the caller's role in the database on every request, so a demoted admin loses access at once.</summary>
public sealed class AdminRequirementHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : AuthorizationHandler<AdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        var userId = currentUser.UserId;
        if (userId is not null && await db.Users.AnyAsync(u => u.Id == userId && u.Role == UserRole.Admin))
            context.Succeed(requirement);
    }
}
