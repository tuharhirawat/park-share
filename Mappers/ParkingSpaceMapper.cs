using ParkMitra_BE.DTOs.ParkingSpace.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Mappers
{
    public static class ParkingSpaceMapper
    {
        public static T Map<T>(parking_space s, (int Car, int Bike) slots) where T : AdminSpaceListItemDto, new()
        {
            var images = s.image_urls ?? new List<string>();
            return new T
            {
                Id = s.id,
                Reference = "SP-" + s.id.ToString("N")[..8].ToUpperInvariant(),
                Status = ToStatus(s.listing_status, s.available),
                Title = s.title,
                Address = s.address,
                City = s.city?.name ?? string.Empty,
                HostId = s.user_id,
                HostName = s.user?.full_name ?? string.Empty,
                HostMobile = s.user?.mobile_number,
                PricePerHour = s.price_per_hour,
                PricePerDay = s.price_per_day,
                CarSlots = slots.Car,
                BikeSlots = slots.Bike,
                ImageUrl = images.FirstOrDefault(),
                ImageCount = images.Count,
                Features = s.features ?? new List<string>(),
                CreatedAt = s.created_at,
                ReviewedAt = s.reviewed_at,
                ReapplyCount = s.reapply_count
            };
        }

        private static AdminSpaceStatus ToStatus(string listingStatus, bool available)
        {
            return listingStatus switch
            {
                "pending" => AdminSpaceStatus.pending,
                "rejected" => AdminSpaceStatus.rejected,
                "approved" => available
                    ? AdminSpaceStatus.live
                    : AdminSpaceStatus.disabled,
                _ => throw new InvalidOperationException("Invalid listing status.")
            };
        }
    }
}
