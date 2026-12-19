using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Helpers
{
    public static class PricingCalculator
    {
        public static PricingResultDto Calculate(pricing_setting rates, decimal basePrice)
        {
            var serviceFee = rates.service_fee_enabled ? Round(basePrice * rates.service_fee_percent / 100m) : 0m;
            var gst = rates.gst_enabled ? Round(serviceFee * rates.gst_percent / 100m) : 0m;
            var commission = Round(basePrice * rates.host_commission_percent / 100m);

            return new PricingResultDto
            {
                BasePrice = basePrice,
                ServiceFee = serviceFee,
                Gst = gst,
                HostCommission = commission,
                HostPayout = basePrice - commission,
                TotalPayable = basePrice + serviceFee + gst,
                Version = "s" + rates.id
            };
        }

        public static decimal CalculateBasePrice(parking_space space, DateOnly bookingDate, int durationMinutes, bool isFullDay)
        {
            var isToday = CurrentTimeZoneValidator.IsTodayInTimezone(bookingDate, space.timezone);

            if (isFullDay && !isToday)
                return space.price_per_day ?? Round(space.price_per_hour * 24m);

            return Round(space.price_per_hour * durationMinutes / 60m);
        }

        private static decimal Round(decimal value) => Math.Round(value, MidpointRounding.AwayFromZero);
    }
}