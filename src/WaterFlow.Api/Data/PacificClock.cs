using System.Globalization;

namespace WaterFlow.Api.Data;

public static class PacificClock
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.TryFindSystemTimeZoneById("America/Los_Angeles", out var pacific)
        ? pacific
        : TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");

    public static bool TryDate(string text, out DateOnly value) =>
        DateOnly.TryParseExact(
            text,
            ["yyyy-MM-dd", "M/d/yyyy"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out value);

    public static DateTimeOffset MidnightUtc(DateOnly date)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Zone), TimeSpan.Zero);
    }

    public static DateOnly Date(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Zone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    public static DateOnly Today() => Date(DateTimeOffset.UtcNow);

    public static string DayText(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string DayText(DateTimeOffset instant) => DayText(Date(instant));
}
