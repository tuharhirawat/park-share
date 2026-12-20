using System.Globalization;

namespace ParkMitra_BE.Helpers;

public static class IstMonth
{
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static DateTime NowIst() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Ist);

    public static DateOnly TodayIst() => DateOnly.FromDateTime(NowIst());
    
    public static DateTime ToUtc(DateTime istLocal) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(istLocal, DateTimeKind.Unspecified), Ist);
    
    public static DateTime ToIst(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Ist);

    public static bool TryParse(string? month, out DateTime monthStartIst, out string? error)
    {
        var now = NowIst();
        var current = new DateTime(now.Year, now.Month, 1);
        monthStartIst = current;
        error = null;

        if (string.IsNullOrWhiteSpace(month)) return true;

        if (!DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        { error = "Month must be in the format yyyy-MM."; return false; }
        if (parsed > current) { error = "Month cannot be in the future."; return false; }
        if (parsed < new DateTime(2024, 1, 1)) { error = "Month is too far in the past."; return false; }

        monthStartIst = parsed;
        return true;
    }

    public static (DateTime FromUtc, DateTime ToUtc) Range(DateTime monthStartIst) =>
        (ToUtc(monthStartIst), ToUtc(monthStartIst.AddMonths(1)));
}