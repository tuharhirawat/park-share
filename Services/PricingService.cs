using Microsoft.Extensions.Options;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Models;
using ParkMitra_BE.Options;
using ParkMitra_BE.Helpers;

namespace ParkMitra_BE.Services
{
    public class PricingService
    {
        private readonly PricingOptions _pricing;
        private readonly CurrentTimeZoneValidator _currentTznValidator;

        public PricingService(IOptions<PricingOptions> options, CurrentTimeZoneValidator currentTznValidator)
        {
            _pricing = options.Value;
            _currentTznValidator = currentTznValidator;
        }

        public PricingResultDto Calculate(decimal basePrice)
        {
            var serviceFee = _pricing.ServiceFeeEnabled
                ? Math.Round(basePrice * _pricing.ServiceFeePercent / 100m, MidpointRounding.AwayFromZero)
                : 0m;

            var gst = _pricing.GstEnabled
                ? Math.Round(serviceFee * _pricing.GstPercent / 100m, MidpointRounding.AwayFromZero)
                : 0m;

            var hostCommission = Math.Round(basePrice * _pricing.HostCommissionPercent / 100m, MidpointRounding.AwayFromZero);

            return new PricingResultDto
            {
                BasePrice = basePrice,
                ServiceFee = serviceFee,
                Gst = gst,
                HostCommission = hostCommission,
                HostPayout = basePrice - hostCommission,
                TotalPayable = basePrice + serviceFee + gst,
                Version = _pricing.Version
            };
        }

        public decimal CalculateBasePrice(parking_space space, DateOnly bookingDate, int durationMinutes, bool isFullDay)
        {
            if (isFullDay && !(_currentTznValidator.IsTodayInTimezone(bookingDate, space.timezone)))
            {
                return space.price_per_day
                    ?? Math.Round(space.price_per_hour * 24m, MidpointRounding.AwayFromZero);
            }

            return Math.Round(space.price_per_hour * durationMinutes / 60m, MidpointRounding.AwayFromZero);
        }
    }
}
