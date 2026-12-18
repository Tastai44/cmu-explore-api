using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Users;

public interface IUserService
{
    /// <summary>
    /// <c>PUT /api/users/me</c> (the frontend's <c>ensureProfile()</c>): creates the caller's profile on first sign-in
    /// and marks them active. The id and email always come from the token.
    /// </summary>
    Task<EnsureProfileResult> EnsureProfileAsync(EnsureProfileRequest request, CancellationToken cancellationToken);
}

public sealed class UserService(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock) : IUserService
{
    /// <summary>The frontend's defaults for a new profile (AuthProvider.ensureProfile).</summary>
    private const string DefaultFaculty = "None";
    private const string DefaultPhoto = "default.png";

    public async Task<EnsureProfileResult> EnsureProfileAsync(EnsureProfileRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var user = await LoadAsync(userId, cancellationToken);
        if (user is not null)
            return await ActivateAsync(user, created: false, cancellationToken);

        var email = currentUser.Email;
        if (string.IsNullOrWhiteSpace(email))
            throw new UnauthorizedException("The sign-in token has no email address.");

        var (firstName, lastName) = Names(request, email);
        user = User.Create(userId, email, firstName, lastName, clock.GetUtcNow().UtcDateTime);
        user.UpdateProfile("", firstName, lastName, DefaultFaculty, "", "", "");
        user.SetPhotos(DefaultPhoto, DefaultPhoto);
        db.Users.Add(user);
        try
        {
            return await ActivateAsync(user, created: true, cancellationToken);
        }
        catch (DbUpdateException)
        {
            // At first sign-in the browser often sends several PUT /users/me at once: another one created the
            // profile first. Anything else (e.g. the email belongs to another account) still fails as a conflict.
            db.ChangeTracker.Clear();
            var existing = await LoadAsync(userId, cancellationToken);
            if (existing is null)
                throw;
            return await ActivateAsync(existing, created: false, cancellationToken);
        }
    }

    private Task<User?> LoadAsync(string userId, CancellationToken cancellationToken) =>
        db.Users
            .Include(u => u.Friendships)
            .Include(u => u.SavedPosts)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    private async Task<EnsureProfileResult> ActivateAsync(User user, bool created, CancellationToken cancellationToken)
    {
        user.SetActive(true);
        await db.SaveChangesAsync(cancellationToken);
        return new EnsureProfileResult(user.ToDto(user.Id, viewerIsAdmin: false), created);
    }

    /// <summary>Request names, then the provider's given/family names, then its full name, then the email prefix.</summary>
    private (string First, string Last) Names(EnsureProfileRequest request, string email)
    {
        if (!string.IsNullOrWhiteSpace(request.FirstName) || !string.IsNullOrWhiteSpace(request.LastName))
            return (request.FirstName?.Trim() ?? "", request.LastName?.Trim() ?? "");
        if (!string.IsNullOrWhiteSpace(currentUser.FirstName) || !string.IsNullOrWhiteSpace(currentUser.LastName))
            return (currentUser.FirstName?.Trim() ?? "", currentUser.LastName?.Trim() ?? "");
        if (!string.IsNullOrWhiteSpace(currentUser.FullName))
        {
            var parts = currentUser.FullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            return (parts[0], parts.Length > 1 ? parts[1].Trim() : "");
        }
        return (email.Split('@')[0], "");
    }
}
