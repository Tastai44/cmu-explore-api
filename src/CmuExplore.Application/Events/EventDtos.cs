using CmuExplore.Application.Posts;

namespace CmuExplore.Application.Events;

/// <summary>The frontend's <c>EventPost</c> (src/interface/Event.tsx).</summary>
public sealed record EventDto(
    string EventId,
    string Title,
    // YYYY-MM-DD and HH:mm
    string StartDate,
    string StartTime,
    string EndDate,
    string EndTime,
    string Location,
    string Topic,
    int AgeRage,
    string Details,
    string Status,
    string CoverPhoto,
    IReadOnlyList<InterestDto> Interest,
    IReadOnlyList<ShareUserDto> ShareUsers,
    string Owner,
    string CreateAt,
    string? UpdateAt,
    // All reports for admins; only the caller's own reports for everyone else.
    IReadOnlyList<EventReportDto> ReportEvent,
    IReadOnlyList<string> Participants,
    string DateCreated);

public sealed record InterestDto(string InterestBy, string CreatedAt);

/// <summary>The frontend's <c>EventReport</c>.</summary>
public sealed record EventReportDto(string Id, string ReportBy, string EventId, string Reason, string CreateAt);

/// <summary><c>GET /api/events</c> query parameters (the frontend's <c>EventFilter</c>).</summary>
public sealed record EventFilter
{
    public string? Owner { get; init; }
    public string? Topic { get; init; }
    /// <summary>"created" (default, newest first) or "startDate" (latest start first).</summary>
    public string? Sort { get; init; }
}
