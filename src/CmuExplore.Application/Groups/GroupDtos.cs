namespace CmuExplore.Application.Groups;

/// <summary>The frontend's <c>IGroup</c> (src/interface/Group.tsx).</summary>
public sealed record GroupDto(
    string GId,
    string GroupName,
    string HostId,
    IReadOnlyList<string> Members,
    string Status,
    string Details,
    string CoverPhoto,
    string CreateAt,
    string? UpdateAt,
    string DateCreated);

/// <summary><c>GET /api/groups</c> query parameters (the frontend's <c>GroupFilter</c>).</summary>
public sealed record GroupFilter
{
    /// <summary>Groups this user belongs to.</summary>
    public string? Member { get; init; }
    public string? HostId { get; init; }
}
