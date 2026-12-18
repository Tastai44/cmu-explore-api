using CmuExplore.Domain.Common;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Domain.Entities;

/// <summary>A group (the frontend's <c>IGroup</c>). The host is always a member.</summary>
public class Group
{
    public string Id { get; private set; } = null!;
    public string Name { get; private set; } = "";
    public string HostId { get; private set; } = null!;
    public GroupPrivacy Status { get; private set; }
    public string Details { get; private set; } = "";
    public string CoverPhoto { get; private set; } = "";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<GroupMember> _members = [];
    public IReadOnlyCollection<GroupMember> Members => _members;

    private Group() { } // EF Core

    public static Group Create(string id, string name, string hostId, GroupPrivacy status, string details,
        string coverPhoto, DateTime createdAtUtc, IEnumerable<string>? memberIds = null)
    {
        var group = new Group
        {
            Id = Guard.Id(id, nameof(Id)),
            HostId = Guard.Id(hostId, nameof(HostId)),
            CreatedAtUtc = Guard.Utc(createdAtUtc),
        };
        group.Apply(name, status, details, coverPhoto);
        group.AddMembers([group.HostId, .. memberIds ?? []]);
        return group;
    }

    public void Update(string name, GroupPrivacy status, string details, string coverPhoto, DateTime atUtc)
    {
        Apply(name, status, details, coverPhoto);
        UpdatedAtUtc = Guard.Utc(atUtc);
    }

    private void Apply(string name, GroupPrivacy status, string details, string coverPhoto)
    {
        Name = Guard.Required(name, nameof(Name), Limits.Title);
        Status = Guard.DefinedEnum(status, nameof(Status));
        Details = Guard.Text(details, nameof(Details), Limits.LongText);
        CoverPhoto = Guard.Text(coverPhoto, nameof(CoverPhoto), Limits.FileName);
    }

    public bool IsMember(string userId) => _members.Any(m => m.UserId == userId);

    /// <summary>Adds the users who aren't members yet.</summary>
    public void AddMembers(IEnumerable<string> userIds)
    {
        foreach (var userId in userIds.Distinct())
        {
            if (!IsMember(userId))
                _members.Add(new GroupMember(Id, Guard.Id(userId, nameof(GroupMember.UserId))));
        }
    }

    /// <summary>Replaces the member list. The host stays a member even when the list leaves them out.</summary>
    public void SetMembers(IEnumerable<string> userIds)
    {
        var wanted = userIds.Append(HostId).ToHashSet();
        _members.RemoveAll(m => !wanted.Contains(m.UserId));
        AddMembers(wanted);
    }

    /// <summary>Removes a member. The host can't be removed: that is a no-op (false), as in the frontend.</summary>
    public bool RemoveMember(string userId) => userId != HostId && _members.RemoveAll(m => m.UserId == userId) > 0;
}

public class GroupMember(string groupId, string userId)
{
    public string GroupId { get; private set; } = groupId;
    public string UserId { get; private set; } = userId;
}
