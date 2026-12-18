using System.Linq.Expressions;
using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Application.Posts;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Events;

public interface IEventQueries
{
    Task<IReadOnlyList<EventDto>> ListAsync(EventFilter filter, CancellationToken cancellationToken);
    Task<EventDto> GetAsync(string id, CancellationToken cancellationToken);
}

public sealed class EventQueries(IApplicationDbContext db, IViewerContext viewers) : IEventQueries
{
    public async Task<IReadOnlyList<EventDto>> ListAsync(EventFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = WithChildren(db.Events).Where(VisibleTo(viewer));

        if (!string.IsNullOrWhiteSpace(filter.Owner))
            query = query.Where(e => e.OwnerId == filter.Owner);
        if (!string.IsNullOrWhiteSpace(filter.Topic))
            query = query.Where(e => e.Topic == filter.Topic);

        query = filter.Sort switch
        {
            null or "" or "created" => query.OrderByDescending(e => e.CreatedAtUtc).ThenBy(e => e.Id),
            "startDate" => query.OrderByDescending(e => e.StartDate).ThenByDescending(e => e.CreatedAtUtc).ThenBy(e => e.Id),
            _ => throw QueryValidation.Invalid("sort", "sort must be 'created' or 'startDate'."),
        };

        return (await query.ToListAsync(cancellationToken)).Select(e => e.ToDto(viewer)).ToList();
    }

    public async Task<EventDto> GetAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var e = await WithChildren(db.Events).Where(VisibleTo(viewer)).SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Event", id);
        return e.ToDto(viewer);
    }

    /// <summary>The same rule as posts: owner, Public, or Friend for the owner's friends; admins see all.</summary>
    public static Expression<Func<Event, bool>> VisibleTo(Viewer viewer)
    {
        if (viewer.IsAdmin)
            return _ => true;
        var (userId, friends) = (viewer.UserId, viewer.FriendIds.ToList());
        return e => e.OwnerId == userId || e.Status == Visibility.Public ||
                    (e.Status == Visibility.Friend && friends.Contains(e.OwnerId));
    }

    private static IQueryable<Event> WithChildren(IQueryable<Event> events) => events.AsNoTracking()
        .Include(e => e.Interests)
        .Include(e => e.Shares)
        .Include(e => e.Reports)
        .Include(e => e.Participants);
}

public static class EventMappings
{
    public static EventDto ToDto(this Event e, Viewer viewer) => new(
        EventId: e.Id,
        Title: e.Title,
        StartDate: ApiFormats.EventDate(e.StartDate),
        StartTime: ApiFormats.EventTime(e.StartTime),
        EndDate: ApiFormats.EventDate(e.EndDate),
        EndTime: ApiFormats.EventTime(e.EndTime),
        Location: e.Location,
        Topic: e.Topic,
        AgeRage: e.AgeRange,
        Details: e.Details,
        Status: e.Status.ToString(),
        CoverPhoto: e.CoverPhoto,
        Interest: e.Interests.OrderBy(i => i.CreatedAtUtc)
            .Select(i => new InterestDto(i.UserId, ApiFormats.Timestamp(i.CreatedAtUtc))).ToList(),
        ShareUsers: e.Shares.OrderBy(s => s.CreatedAtUtc)
            .Select(s => new ShareUserDto(s.ShareBy, s.ShareTo, s.Status, ApiFormats.Timestamp(s.CreatedAtUtc), s.Id)).ToList(),
        Owner: e.OwnerId,
        CreateAt: ApiFormats.Timestamp(e.CreatedAtUtc),
        UpdateAt: ApiFormats.Timestamp(e.UpdatedAtUtc),
        ReportEvent: e.Reports.Where(r => viewer.IsAdmin || r.ReporterId == viewer.UserId).OrderBy(r => r.CreatedAtUtc)
            .Select(r => new EventReportDto(r.Id, r.ReporterId, r.EventId, r.Reason, ApiFormats.Timestamp(r.CreatedAtUtc))).ToList(),
        Participants: e.Participants.Select(p => p.ParticipantId).ToList(),
        DateCreated: ApiFormats.Timestamp(e.CreatedAtUtc));
}
