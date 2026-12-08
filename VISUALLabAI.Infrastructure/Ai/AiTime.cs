using System.Globalization;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>Provider days start at midnight in the provider's zone (GW-04); student days in the school's zone (GW-07).</summary>
public static class AiTime
{
    public static TimeZoneInfo Zone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }

    public static bool IsKnownZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        try { TimeZoneInfo.FindSystemTimeZoneById(id); return true; }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return false; }
    }

    /// <summary>UTC instant of the most recent local midnight in <paramref name="zoneId"/>.</summary>
    public static DateTime DayStartUtc(string? zoneId, DateTime nowUtc)
    {
        var zone = Zone(zoneId);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), zone);
        return ToUtc(local.Date, zone);
    }

    /// <summary>UTC instant of the next local midnight in <paramref name="zoneId"/>.</summary>
    public static DateTime NextResetUtc(string? zoneId, DateTime nowUtc)
    {
        var zone = Zone(zoneId);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), zone);
        return ToUtc(local.Date.AddDays(1), zone);
    }

    public static DateOnly LocalDate(string? zoneId, DateTime nowUtc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), Zone(zoneId)));

    /// <summary>"4:00 PM": when <paramref name="utc"/> happens on the school's clock.</summary>
    public static string ClockLabel(DateTime utc, string? displayZoneId) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone(displayZoneId))
            .ToString("h:mm tt", CultureInfo.InvariantCulture);

    private static DateTime ToUtc(DateTime localMidnight, TimeZoneInfo zone)
    {
        var unspecified = DateTime.SpecifyKind(localMidnight, DateTimeKind.Unspecified);
        // A DST jump can skip midnight; the first valid minute after it is the day's start.
        while (zone.IsInvalidTime(unspecified)) unspecified = unspecified.AddMinutes(30);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, zone);
    }
}
