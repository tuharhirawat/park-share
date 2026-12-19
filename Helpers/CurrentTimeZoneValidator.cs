namespace ParkMitra_BE.Helpers
{
    public static class CurrentTimeZoneValidator
    {
        public static bool IsTodayInTimezone(DateOnly date, string timezoneId)
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
                var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
                return DateOnly.FromDateTime(nowLocal) == date;
            }
            catch
            {
                return date == DateOnly.FromDateTime(DateTime.UtcNow);
            }
        }
    }
}
