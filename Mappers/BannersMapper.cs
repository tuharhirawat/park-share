using ParkMitra_BE.DTOs.Banner.Admin;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Mappers
{
    public class BannersMapper
    {
        public static AdminBannerDto Map(banner b, DateTime now, Dictionary<Guid, string?> names) => new()
        {
            Id = b.id,
            Title = b.title,
            BannerType = b.banner_type,
            AltText = b.alt_text,
            ImageUrl = b.image_url,
            LinkUrl = b.link_url,
            DisplayOrder = b.display_order,
            IsActive = b.is_active,
            Status = ToStatus(b, now),
            StartDate = b.start_date,
            EndDate = b.end_date,
            CreatedBy = b.created_by,
            CreatedByName = names.GetValueOrDefault(b.created_by),
            CreatedAt = b.created_at,
            UpdatedBy = b.updated_by,
            UpdatedByName = b.updated_by.HasValue ? names.GetValueOrDefault(b.updated_by.Value) : null,
            UpdatedAt = b.updated_at
        };

        private static string ToStatus(banner b, DateTime now) =>
            b.end_date < now ? "expired" :
            !b.is_active ? "hidden" :
            b.start_date > now ? "scheduled" : "live";
    }
}
