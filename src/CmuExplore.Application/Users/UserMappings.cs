using CmuExplore.Application.Common.Formatting;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Application.Users;

public static class UserMappings
{
    /// <summary>
    /// Shapes a user for <paramref name="viewerId"/>. Email is shown to the user themselves and to admins only, and
    /// saved posts to the user themselves only (BACKEND_PLAN.md §8). Friendships and saved posts must be loaded.
    /// </summary>
    public static UserDto ToDto(this User user, string? viewerId, bool viewerIsAdmin)
    {
        var isSelf = user.Id == viewerId;
        return new UserDto(
            Uid: user.Id,
            Username: user.Username,
            UserRole: user.Role == UserRole.Admin ? "admin" : "user",
            FirstName: user.FirstName,
            LastName: user.LastName,
            Email: isSelf || viewerIsAdmin ? user.Email : "",
            ProfilePhoto: user.ProfilePhoto,
            CoverPhoto: user.CoverPhoto,
            AboutMe: user.AboutMe,
            Faculty: user.Faculty,
            Instagram: user.Instagram,
            Year: user.Year,
            IsActive: user.IsActive,
            FriendList: user.Friendships.OrderBy(f => f.CreatedAtUtc)
                .Select(f => new FriendDto(f.FriendId, ApiFormats.Timestamp(f.CreatedAtUtc))).ToList(),
            SavedPosts: isSelf
                ? user.SavedPosts.OrderBy(s => s.SavedAtUtc).Select(s => new SavedPostDto(s.PostId, ApiFormats.Timestamp(s.SavedAtUtc))).ToList()
                : [],
            CreatedAt: ApiFormats.Timestamp(user.CreatedAtUtc));
    }
}
