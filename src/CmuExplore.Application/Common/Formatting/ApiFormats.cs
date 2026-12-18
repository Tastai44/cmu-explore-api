using System.Globalization;

namespace CmuExplore.Application.Common.Formatting;

/// <summary>
/// How values look in the JSON. Timestamps are ISO-8601 UTC with milliseconds, like JavaScript's
/// <c>toISOString()</c>; the frontend's <c>parseDate</c> reads them. Calendar values keep the frontend's formats.
/// </summary>
public static class ApiFormats
{
    public static string Timestamp(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    public static string? Timestamp(DateTime? utc) => utc is { } value ? Timestamp(value) : null;

    /// <summary>A post's <c>date</c>: M/D/YYYY (what <c>toLocaleDateString("en-US")</c> writes).</summary>
    public static string PostDate(DateOnly date) => date.ToString("M/d/yyyy", CultureInfo.InvariantCulture);

    public static bool TryParsePostDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, ["M/d/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>An event's <c>startDate</c>/<c>endDate</c>: YYYY-MM-DD (a date input's value).</summary>
    public static string EventDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>An event's <c>startTime</c>/<c>endTime</c>: HH:mm (a time input's value).</summary>
    public static string EventTime(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
