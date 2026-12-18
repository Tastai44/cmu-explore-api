using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Groups;

public interface IGroupQueries
{
    Task<IReadOnlyList<GroupDto>> ListAsync(GroupFilter filter, CancellationToken cancellationToken);
    Task<GroupDto> GetAsync(string id, CancellationToken cancellationToken);
}

/// <summary>
/// Every signed-in user can see every group (private ones too: the UI shows them with a lock and lets people ask to
/// join). What a private group hides is its posts and chat, which their own queries check.
/// </summary>
public sealed class GroupQueries(IApplicationDbContext db, IViewerContext viewers) : IGroupQueries
{
    public async Task<IReadOnlyList<GroupDto>> ListAsync(GroupFilter filter, CancellationToken cancellationToken)
    {
        await viewers.GetAsync(cancellationToken); // signed in
        var query = db.Groups.AsNoTracking().Include(g => g.Members).AsQueryable();
        if (!string.IsNullOrWhiteSpace(filter.Member))
            query = query.Where(g => g.Members.Any(m => m.UserId == filter.Member));
        if (!string.IsNullOrWhiteSpace(filter.HostId))
            query = query.Where(g => g.HostId == filter.HostId);

        var groups = await query.OrderByDescending(g => g.CreatedAtUtc).ThenBy(g => g.Id).ToListAsync(cancellationToken);
        return groups.Select(g => g.ToDto()).ToList();
    }

    public async Task<GroupDto> GetAsync(string id, CancellationToken cancellationToken)
    {
        await viewers.GetAsync(cancellationToken);
        var group = await db.Groups.AsNoTracking().Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new NotFoundException("Group", id);
        return group.ToDto();
    }
}

public static class GroupMappings
{
    /// <summary>Members are listed host first, then by id (join order isn't stored).</summary>
    public static GroupDto ToDto(this Group g) => new(
        GId: g.Id,
        GroupName: g.Name,
        HostId: g.HostId,
        Members: g.Members.Select(m => m.UserId).OrderBy(id => id == g.HostId ? 0 : 1).ThenBy(id => id, StringComparer.Ordinal).ToList(),
        Status: g.Status.ToString(),
        Details: g.Details,
        CoverPhoto: g.CoverPhoto,
        CreateAt: ApiFormats.Timestamp(g.CreatedAtUtc),
        UpdateAt: ApiFormats.Timestamp(g.UpdatedAtUtc),
        DateCreated: ApiFormats.Timestamp(g.CreatedAtUtc));
}
