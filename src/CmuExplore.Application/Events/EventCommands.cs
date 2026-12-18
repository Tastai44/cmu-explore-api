using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Application.Posts;
using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Events;

/// <summary><c>POST /api/events</c>. The owner is the caller. Dates YYYY-MM-DD, times HH:mm.</summary>
public sealed record CreateEventRequest(
    string? EventId,
    string? Title,
    string? StartDate,
    string? StartTime,
    string? EndDate,
    string? EndTime,
    string? Location,
    string? Topic,
    int? AgeRage,
    string? Details,
    string? Status,
    string? CoverPhoto);

/// <summary><c>PATCH /api/events/{id}</c>: the editable fields; null or missing keeps the current value.</summary>
public sealed record UpdateEventRequest(
    string? Title,
    string? StartDate,
    string? StartTime,
    string? EndDate,
    string? EndTime,
    string? Location,
    string? Topic,
    int? AgeRage,
    string? Details,
    string? Status,
    string? CoverPhoto);

public interface IEventCommands
{
    Task<EventDto> CreateAsync(CreateEventRequest request, CancellationToken cancellationToken);
    Task<EventDto> UpdateAsync(string id, UpdateEventRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(string id, CancellationToken cancellationToken);
    Task AddInterestAsync(string id, CancellationToken cancellationToken);
    Task RemoveInterestAsync(string id, string userId, CancellationToken cancellationToken);
    Task<ShareUserDto> AddShareAsync(string id, AddShareRequest request, CancellationToken cancellationToken);
    Task RemoveShareAsync(string id, string shareId, CancellationToken cancellationToken);
    Task<EventReportDto> AddReportAsync(string id, AddReportRequest request, CancellationToken cancellationToken);
    Task RemoveReportAsync(string id, string reportId, CancellationToken cancellationToken);
}

/// <summary>Event writes: the same rules as posts (BACKEND_PLAN.md §8).</summary>
public sealed class EventCommands(IApplicationDbContext db, IViewerContext viewers, IEventQueries queries, TimeProvider clock)
    : IEventCommands
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<EventDto> CreateAsync(CreateEventRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        viewer.RequireProfile();
        var details = Details(request.Title, request.StartDate, request.StartTime, request.EndDate, request.EndTime, request.Location,
            request.Topic, request.AgeRage, request.Details, request.Status, request.CoverPhoto, current: null);
        var e = Event.Create(Inputs.IdOrNew(request.EventId), viewer.UserId, details, Now);
        db.Events.Add(e);
        await db.SaveChangesAsync(cancellationToken);
        return await queries.GetAsync(e.Id, cancellationToken);
    }

    public async Task<EventDto> UpdateAsync(string id, UpdateEventRequest request, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q, cancellationToken);
        if (e.OwnerId != viewer.UserId)
            throw new ForbiddenException("Only the owner can edit an event.");
        e.Update(Details(request.Title, request.StartDate, request.StartTime, request.EndDate, request.EndTime, request.Location,
            request.Topic, request.AgeRage, request.Details, request.Status, request.CoverPhoto, current: e), Now);
        await db.SaveChangesAsync(cancellationToken);
        return await queries.GetAsync(e.Id, cancellationToken);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q, cancellationToken);
        if (e.OwnerId != viewer.UserId && !viewer.IsAdmin)
            throw new ForbiddenException("Only the owner or an admin can delete an event.");
        db.Events.Remove(e);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddInterestAsync(string id, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q.Include(x => x.Interests), cancellationToken);
        viewer.RequireProfile();
        if (e.AddInterest(viewer.UserId, Now))
            await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveInterestAsync(string id, string userId, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q.Include(x => x.Interests), cancellationToken);
        if (userId != viewer.UserId)
            throw new ForbiddenException("You can only remove your own interest.");
        if (e.RemoveInterest(userId))
            await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ShareUserDto> AddShareAsync(string id, AddShareRequest request, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q.Include(x => x.Shares).Include(x => x.Participants), cancellationToken);
        viewer.RequireProfile();
        var participant = string.IsNullOrWhiteSpace(request.ParticipantUid) ? viewer.UserId : request.ParticipantUid;
        var shareTo = request.ShareTo ?? "";
        Inputs.CheckShareTargets(viewer, participant, shareTo);
        var share = e.AddShare(EntityId.New(), viewer.UserId, shareTo, Inputs.ShareStatus(request.Status), participant, Now);
        await db.SaveChangesAsync(cancellationToken);
        return new ShareUserDto(share.ShareBy, share.ShareTo, share.Status, ApiFormats.Timestamp(share.CreatedAtUtc), share.Id);
    }

    public async Task RemoveShareAsync(string id, string shareId, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q.Include(x => x.Shares), cancellationToken);
        var share = e.Shares.SingleOrDefault(s => s.Id == shareId) ?? throw new NotFoundException("Share", shareId);
        if (share.ShareBy != viewer.UserId && e.OwnerId != viewer.UserId)
            throw new ForbiddenException("Only the sharer or the event's owner can remove a share.");
        e.RemoveShare(shareId);
        await db.RemoveFromSourcesAsync([shareId], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<EventReportDto> AddReportAsync(string id, AddReportRequest request, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q.Include(x => x.Reports), cancellationToken);
        viewer.RequireProfile();
        var reportId = Inputs.IdOrNew(request.Id);
        if (e.Reports.Any(r => r.Id == reportId))
            throw new ConflictException($"Report '{reportId}' already exists.");
        var report = e.AddReport(reportId, viewer.UserId, Inputs.Required(request.Reason, "reason"), Now);
        await db.SaveChangesAsync(cancellationToken);
        return new EventReportDto(report.Id, report.ReporterId, report.EventId, report.Reason, ApiFormats.Timestamp(report.CreatedAtUtc));
    }

    public async Task RemoveReportAsync(string id, string reportId, CancellationToken cancellationToken)
    {
        var (e, viewer) = await LoadAsync(id, q => q.Include(x => x.Reports), cancellationToken);
        if (!viewer.IsAdmin)
            throw new ForbiddenException("Only admins handle reports.");
        if (!e.RemoveReport(reportId))
            throw new NotFoundException("Report", reportId);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Event Event, Viewer Viewer)> LoadAsync(string id, Func<IQueryable<Event>, IQueryable<Event>> include,
        CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var e = await include(db.Events).Where(EventQueries.VisibleTo(viewer)).SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Event", id);
        return (e, viewer);
    }

    /// <summary>Builds the event's fields from the request, keeping <paramref name="current"/>'s where none are sent.</summary>
    private static EventDetails Details(string? title, string? startDate, string? startTime, string? endDate, string? endTime,
        string? location, string? topic, int? ageRange, string? details, string? status, string? coverPhoto, Event? current)
    {
        var start = (Date: startDate is null && current is not null ? current.StartDate : Inputs.EventDate(startDate, "startDate"),
            Time: startTime is null && current is not null ? current.StartTime : Inputs.EventTime(startTime, "startTime"));
        var end = (Date: endDate is null && current is not null ? current.EndDate : Inputs.EventDate(endDate, "endDate"),
            Time: endTime is null && current is not null ? current.EndTime : Inputs.EventTime(endTime, "endTime"));
        if (end.Date.ToDateTime(end.Time) < start.Date.ToDateTime(start.Time))
            throw QueryValidation.Invalid("endDate", "The event can't end before it starts.");

        return new EventDetails(
            title ?? current?.Title ?? Inputs.Required(title, "title"),
            start.Date, start.Time, end.Date, end.Time,
            location ?? current?.Location ?? "",
            topic ?? current?.Topic ?? "",
            ageRange ?? current?.AgeRange ?? 0,
            details ?? current?.Details ?? "",
            status is null && current is not null ? current.Status : Inputs.Enum<Visibility>(status, "status"),
            coverPhoto ?? current?.CoverPhoto ?? "");
    }
}
