using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Models;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services
{
    public class PricingService
    {
        private readonly PricingSettingsRepository _settings;
        private readonly CurrentTimeZoneValidator _currentTznValidator;

        public PricingService(PricingSettingsRepository settings, CurrentTimeZoneValidator currentTznValidator)
        {
            _settings = settings;
            _currentTznValidator = currentTznValidator;
        }

        public async Task<PricingResultDto> CalculateAsync(decimal basePrice)
        {
            var p = await _settings.GetCurrentAsync()
                ?? throw new InvalidDataException("pricing_settings is empty. Update the pricing details in Database");

            var serviceFee = p.service_fee_enabled
                ? Math.Round(basePrice * p.service_fee_percent / 100m, MidpointRounding.AwayFromZero)
                : 0m;

            var gst = p.gst_enabled
                ? Math.Round(serviceFee * p.gst_percent / 100m, MidpointRounding.AwayFromZero)
                : 0m;

            var hostCommission = Math.Round(basePrice * p.host_commission_percent / 100m, MidpointRounding.AwayFromZero);

            return new PricingResultDto
            {
                BasePrice = basePrice,
                ServiceFee = serviceFee,
                Gst = gst,
                HostCommission = hostCommission,
                HostPayout = basePrice - hostCommission,
                TotalPayable = basePrice + serviceFee + gst,
                Version = "s" + p.id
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
