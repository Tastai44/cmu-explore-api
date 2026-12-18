using System.Globalization;
using CmuExplore.Domain.Common;

namespace CmuExplore.Application.Common.Access;

/// <summary>Parsing and checks shared by the write use cases. Bad input is a 400 naming the JSON field.</summary>
public static class Inputs
{
    /// <summary>The frontend may send its own id (<c>newId()</c>); an empty one means "assign one".</summary>
    public static string IdOrNew(string? id) => string.IsNullOrWhiteSpace(id) ? EntityId.New() : id.Trim();

    public static TEnum Enum<TEnum>(string? value, string field) where TEnum : struct, Enum =>
        System.Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) && System.Enum.IsDefined(parsed) &&
        !int.TryParse(value, out _)
            ? parsed
            : throw QueryValidation.Invalid(field, $"{field} must be one of: {string.Join(", ", System.Enum.GetNames<TEnum>())}.");

    public static string Required(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw QueryValidation.Invalid(field, $"{field} is required.") : value;

    public static DateOnly EventDate(string? value, string field) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw QueryValidation.Invalid(field, $"{field} must be a date in YYYY-MM-DD format.");

    public static TimeOnly EventTime(string? value, string field) =>
        TimeOnly.TryParseExact(value, ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw QueryValidation.Invalid(field, $"{field} must be a time in HH:mm format.");

    /// <summary>Share statuses the frontend uses (ShareCard).</summary>
    public static readonly string[] ShareStatuses = ["Public", "Friend", "Group", "Private"];

    public static string ShareStatus(string? value) =>
        ShareStatuses.FirstOrDefault(s => string.Equals(s, value, StringComparison.OrdinalIgnoreCase))
        ?? throw QueryValidation.Invalid("status", $"status must be one of: {string.Join(", ", ShareStatuses)}.");

    /// <summary>
    /// Who or where the caller may share to: themselves, their friends and their groups. Keeps people from putting
    /// content on strangers' profiles or into groups they aren't in.
    /// </summary>
    public static void CheckShareTargets(Viewer viewer, string participantId, string shareTo)
    {
        bool Allowed(string id) => id == viewer.UserId || viewer.IsFriendOf(id) || viewer.GroupIds.Contains(id);
        if (!Allowed(participantId))
            throw new Exceptions.ForbiddenException("You can share only to yourself, your friends or your groups.");
        if (shareTo.Length > 0 && !Allowed(shareTo))
            throw new Exceptions.ForbiddenException("You can share only to yourself, your friends or your groups.");
    }
}

/// <summary>Today's date where the community is (Chiang Mai), for posts that don't send their M/D/YYYY date.</summary>
public static class CommunityTime
{
    private static readonly TimeZoneInfo Zone = Find();

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, Zone));

    private static TimeZoneInfo Find()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "ICT", "ICT");
        }
    }
}
