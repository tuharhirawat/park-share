using ParkMitra_BE.Models;

namespace ParkMitra_BE.Helpers
{
    // TODO(POLICY): these numbers are a WORKING DRAFT, not the final cancellation policy.
    // Decide the final rules first (see TODO.md). This is the only place where the numbers live.
    public static class RefundPolicy
    {
        // "Cancelled at least N hours before the start" -> "X% of the amount paid is refunded".
        // Keep the rows ordered from the most hours to the fewest. Anything later than the last row gets 0%.
        private static readonly (int MinHoursBefore, int RefundPercent)[] Tiers =
        {
            (24, 100),
            (12, 50),
            (6, 25)
        };

        public static int Percent(double hoursBeforeStart)
        {
            foreach (var (minHours, percent) in Tiers)
                if (hoursBeforeStart >= minHours) return percent;

            return 0;
        }

        // Hours between now and the start of the booking, in the parking space's own time zone
        public static double HoursBeforeStart(booking b, string? timezoneId)
        {
            if (b.booking_date is null || b.start_time is null) return 0;

            TimeZoneInfo tz;
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(timezoneId ?? "Asia/Kolkata"); }
            catch { tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }

            var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            var startLocal = b.booking_date.Value.ToDateTime(b.start_time.Value);
            return (startLocal - nowLocal).TotalHours;
        }

        public static decimal RefundAmount(decimal amountPaid, int percent) =>
            Math.Round(amountPaid * percent / 100m, 2, MidpointRounding.AwayFromZero);
    }
}