using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CmuExplore.Infrastructure.Persistence;

/// <summary>
/// Grants or removes the admin role by email, for the <c>grant-admin</c> / <c>revoke-admin</c> commands. A production
/// database has no seed, so this is how its first admin is made (after that person has signed in once).
/// </summary>
public static class AdminRoleCommands
{
    /// <returns>false when no profile has this email.</returns>
    public static async Task<bool> SetRoleByEmailAsync(this IServiceProvider services, string email, UserRole role,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var normalized = email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == normalized, cancellationToken);
        if (user is null)
            return false;
        user.SetRole(role);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
