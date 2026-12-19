namespace ParkMitra_BE.Helpers;

public static class IstMonth
{
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static DateTime NowIst() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Ist);
    
    public static DateOnly TodayIst() => DateOnly.FromDateTime(NowIst());
}