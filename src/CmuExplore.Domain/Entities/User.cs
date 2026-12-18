using CmuExplore.Domain.Common;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Domain.Entities;

/// <summary>
/// A profile (the frontend's <c>User</c>). The id is the Supabase user id (the token's <c>sub</c>) or a seed id.
/// Friendships and saved posts belong to the user.
/// </summary>
public class User
{
    public string Id { get; private set; } = null!;
    /// <summary>Lower-cased.</summary>
    public string Email { get; private set; } = null!;
    public string Username { get; private set; } = "";
    public string FirstName { get; private set; } = "";
    public string LastName { get; private set; } = "";
    public UserRole Role { get; private set; }
    public string Faculty { get; private set; } = "";
    public string Year { get; private set; } = "";
    public string AboutMe { get; private set; } = "";
    public string Instagram { get; private set; } = "";
    /// <summary>File name of the profile photo (see the files store).</summary>
    public string? ProfilePhoto { get; private set; }
    public string? CoverPhoto { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private readonly List<Friendship> _friendships = [];
    /// <summary>One direction of each friendship; the other user holds the reverse row.</summary>
    public IReadOnlyCollection<Friendship> Friendships => _friendships;

    private readonly List<SavedPost> _savedPosts = [];
    public IReadOnlyCollection<SavedPost> SavedPosts => _savedPosts;

    private User() { } // EF Core

    public static User Create(string id, string email, string firstName, string lastName, DateTime createdAtUtc,
        UserRole role = UserRole.User) => new()
    {
        Id = Guard.Id(id, nameof(Id)),
        Email = Guard.Email(email),
        FirstName = Guard.Text(firstName, nameof(FirstName), Limits.Name),
        LastName = Guard.Text(lastName, nameof(LastName), Limits.Name),
        Role = Guard.DefinedEnum(role, nameof(Role)),
        CreatedAtUtc = Guard.Utc(createdAtUtc),
    };

    /// <summary>The fields a user may edit on their own profile. Never id, email or role.</summary>
    public void UpdateProfile(string username, string firstName, string lastName, string faculty, string year,
        string aboutMe, string instagram)
    {
        Username = Guard.Text(username, nameof(Username), Limits.Name);
        FirstName = Guard.Text(firstName, nameof(FirstName), Limits.Name);
        LastName = Guard.Text(lastName, nameof(LastName), Limits.Name);
        Faculty = Guard.Text(faculty, nameof(Faculty), Limits.ShortText);
        Year = Guard.Text(year, nameof(Year), Limits.ShortText);
        AboutMe = Guard.Text(aboutMe, nameof(AboutMe), Limits.LongText);
        Instagram = Guard.Text(instagram, nameof(Instagram), Limits.ShortText);
    }

    public void SetPhotos(string? profilePhoto, string? coverPhoto)
    {
        ProfilePhoto = Guard.Optional(profilePhoto, nameof(ProfilePhoto), Limits.FileName);
        CoverPhoto = Guard.Optional(coverPhoto, nameof(CoverPhoto), Limits.FileName);
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    /// <summary>Changes the role (the `grant-admin` / `revoke-admin` commands; never from a request).</summary>
    public void SetRole(UserRole role) => Role = Guard.DefinedEnum(role, nameof(Role));

    /// <summary>Adds this user's side of a friendship. Returns false if it already exists.</summary>
    public bool AddFriend(string friendId, DateTime atUtc)
    {
        if (friendId == Id)
            throw new DomainException("A user can't be their own friend.");
        if (_friendships.Any(f => f.FriendId == friendId))
            return false;
        _friendships.Add(new Friendship(Id, Guard.Id(friendId, nameof(Friendship.FriendId)), Guard.Utc(atUtc)));
        return true;
    }

    public bool RemoveFriend(string friendId) => _friendships.RemoveAll(f => f.FriendId == friendId) > 0;

    /// <summary>Saves a post; a no-op (false) if it's already saved.</summary>
    public bool SavePost(string postId, DateTime atUtc)
    {
        if (_savedPosts.Any(s => s.PostId == postId))
            return false;
        _savedPosts.Add(new SavedPost(Id, Guard.Id(postId, nameof(SavedPost.PostId)), Guard.Utc(atUtc)));
        return true;
    }

    public bool UnsavePost(string postId) => _savedPosts.RemoveAll(s => s.PostId == postId) > 0;
}

/// <summary>One direction of a friendship, as the frontend's <c>friendList</c> entry.</summary>
public class Friendship(string userId, string friendId, DateTime createdAtUtc)
{
    public string UserId { get; private set; } = userId;
    public string FriendId { get; private set; } = friendId;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

public class SavedPost(string userId, string postId, DateTime savedAtUtc)
{
    public string UserId { get; private set; } = userId;
    public string PostId { get; private set; } = postId;
    public DateTime SavedAtUtc { get; private set; } = savedAtUtc;
}
