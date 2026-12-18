using CmuExplore.Domain.Common;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Domain.Entities;

/// <summary>An event (the frontend's <c>EventPost</c>). Interests, shares, reports and participants are deleted with it.</summary>
public class Event
{
    public string Id { get; private set; } = null!;
    public string OwnerId { get; private set; } = null!;
    public string Title { get; private set; } = "";
    /// <summary>The frontend sends YYYY-MM-DD dates and HH:mm times (date and time inputs).</summary>
    public DateOnly StartDate { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public DateOnly EndDate { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public string Location { get; private set; } = "";
    /// <summary>A hashtag, with its '#'.</summary>
    public string Topic { get; private set; } = "";
    /// <summary>Minimum age (the frontend's misspelt <c>ageRage</c>).</summary>
    public int AgeRange { get; private set; }
    public string Details { get; private set; } = "";
    public Visibility Status { get; private set; }
    public string CoverPhoto { get; private set; } = "";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<EventInterest> _interests = [];
    public IReadOnlyCollection<EventInterest> Interests => _interests;
    private readonly List<EventShare> _shares = [];
    public IReadOnlyCollection<EventShare> Shares => _shares;
    private readonly List<EventReport> _reports = [];
    public IReadOnlyCollection<EventReport> Reports => _reports;
    private readonly List<EventParticipant> _participants = [];
    public IReadOnlyCollection<EventParticipant> Participants => _participants;

    private Event() { } // EF Core

    public static Event Create(string id, string ownerId, EventDetails details, DateTime createdAtUtc)
    {
        var e = new Event
        {
            Id = Guard.Id(id, nameof(Id)),
            OwnerId = Guard.Id(ownerId, nameof(OwnerId)),
            CreatedAtUtc = Guard.Utc(createdAtUtc),
        };
        e.Apply(details);
        e._participants.Add(new EventParticipant(e.Id, e.OwnerId));
        return e;
    }

    public void Update(EventDetails details, DateTime atUtc)
    {
        Apply(details);
        UpdatedAtUtc = Guard.Utc(atUtc);
    }

    private void Apply(EventDetails d)
    {
        if (d.AgeRange < 0)
            throw new DomainException("AgeRange can't be negative.");
        Title = Guard.Required(d.Title, nameof(Title), Limits.Title);
        (StartDate, StartTime, EndDate, EndTime) = (d.StartDate, d.StartTime, d.EndDate, d.EndTime);
        Location = Guard.Text(d.Location, nameof(Location), Limits.Location);
        Topic = Guard.Text(d.Topic, nameof(Topic), Limits.ShortText);
        AgeRange = d.AgeRange;
        Details = Guard.Text(d.Details, nameof(Details), Limits.LongText);
        Status = Guard.DefinedEnum(d.Status, nameof(Status));
        CoverPhoto = Guard.Text(d.CoverPhoto, nameof(CoverPhoto), Limits.FileName);
    }

    /// <summary>One interest per user; a second one is a no-op (false).</summary>
    public bool AddInterest(string userId, DateTime atUtc)
    {
        if (_interests.Any(i => i.UserId == userId))
            return false;
        _interests.Add(new EventInterest(Id, Guard.Id(userId, nameof(EventInterest.UserId)), Guard.Utc(atUtc)));
        return true;
    }

    public bool RemoveInterest(string userId) => _interests.RemoveAll(i => i.UserId == userId) > 0;

    public EventShare AddShare(string id, string shareBy, string shareTo, string status, string participantId, DateTime atUtc)
    {
        var share = new EventShare(Guard.Id(id, "Share id"), Id, Guard.Id(shareBy, nameof(EventShare.ShareBy)),
            Guard.Text(shareTo, nameof(EventShare.ShareTo), EntityId.MaxLength),
            Guard.Text(status, nameof(EventShare.Status), Limits.Status), Guard.Utc(atUtc));
        _shares.Add(share);
        if (!_participants.Any(p => p.ParticipantId == participantId))
            _participants.Add(new EventParticipant(Id, Guard.Id(participantId, nameof(EventParticipant.ParticipantId))));
        return share;
    }

    public EventReport AddReport(string id, string reporterId, string reason, DateTime atUtc)
    {
        var report = new EventReport(Guard.Id(id, "Report id"), Id, Guard.Id(reporterId, nameof(EventReport.ReporterId)),
            Guard.Text(reason, nameof(EventReport.Reason), Limits.LongText), Guard.Utc(atUtc));
        _reports.Add(report);
        return report;
    }

    public bool RemoveReport(string reportId) => _reports.RemoveAll(r => r.Id == reportId) > 0;

    /// <summary>Removes one share entry. The participant it added stays, as in the frontend.</summary>
    public bool RemoveShare(string shareId) => _shares.RemoveAll(s => s.Id == shareId) > 0;
}

/// <summary>The editable fields of an event.</summary>
public sealed record EventDetails(
    string Title,
    DateOnly StartDate,
    TimeOnly StartTime,
    DateOnly EndDate,
    TimeOnly EndTime,
    string Location,
    string Topic,
    int AgeRange,
    string Details,
    Visibility Status,
    string CoverPhoto);

public class EventInterest(string eventId, string userId, DateTime createdAtUtc)
{
    public string EventId { get; private set; } = eventId;
    public string UserId { get; private set; } = userId;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

/// <summary>Like <see cref="PostShare"/>: <see cref="ShareTo"/> isn't always a user id.</summary>
public class EventShare(string id, string eventId, string shareBy, string shareTo, string status, DateTime createdAtUtc)
{
    public string Id { get; private set; } = id;
    public string EventId { get; private set; } = eventId;
    public string ShareBy { get; private set; } = shareBy;
    public string ShareTo { get; private set; } = shareTo;
    public string Status { get; private set; } = status;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

public class EventReport(string id, string eventId, string reporterId, string reason, DateTime createdAtUtc)
{
    public string Id { get; private set; } = id;
    public string EventId { get; private set; } = eventId;
    public string ReporterId { get; private set; } = reporterId;
    public string Reason { get; private set; } = reason;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

/// <summary>The owner, or a user or group id the event was shared with.</summary>
public class EventParticipant(string eventId, string participantId)
{
    public string EventId { get; private set; } = eventId;
    public string ParticipantId { get; private set; } = participantId;
}
