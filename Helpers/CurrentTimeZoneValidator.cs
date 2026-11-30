namespace ParkMitra_BE.Helpers
{
    public class CurrentTimeZoneValidator
    {
        public bool IsTodayInTimezone(DateOnly date, string timezoneId)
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
