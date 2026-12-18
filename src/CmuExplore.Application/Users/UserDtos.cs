namespace CmuExplore.Application.Users;

/// <summary>The frontend's <c>User</c> (src/interface/User.tsx).</summary>
public sealed record UserDto(
    string Uid,
    string Username,
    string UserRole,
    string FirstName,
    string LastName,
    // Only for the user themselves and admins; "" for everyone else.
    string Email,
    string? ProfilePhoto,
    string? CoverPhoto,
    string AboutMe,
    string Faculty,
    string Instagram,
    string Year,
    bool IsActive,
    IReadOnlyList<FriendDto> FriendList,
    // Only for the user themselves; empty for everyone else.
    IReadOnlyList<SavedPostDto> SavedPosts,
    string CreatedAt);

/// <summary>The frontend's <c>IFriendList</c>.</summary>
public sealed record FriendDto(string FriendId, string CreatedAt);

/// <summary>The frontend's <c>ISavedPost</c>.</summary>
public sealed record SavedPostDto(string PostId, string SavedAt);

/// <summary>
/// <c>PUT /api/users/me</c>. Names are used only when the profile is first created; when left out they come from
/// the sign-in provider's metadata, then the email address.
/// </summary>
public sealed record EnsureProfileRequest(string? FirstName = null, string? LastName = null);

public sealed record EnsureProfileResult(UserDto User, bool Created);
