using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Banner;

namespace ParkMitra_BE.Services;

public class BannerService
{
    private const int MaxBanners = 20;
    private readonly ApplicationDbContext _context;

    public BannerService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<ActiveBannerDto>> GetActiveBannersAsync()
    {
        var now = DateTime.UtcNow;

        return await _context.banners.AsNoTracking()
            .Where(b => b.is_active && b.start_date <= now && b.end_date >= now)
            .OrderBy(b => b.display_order)
            .ThenByDescending(b => b.created_at)
            .ThenBy(b => b.id)
            .Take(MaxBanners)
            .Select(b => new ActiveBannerDto
            {
                Id = b.id,
                Title = b.title,
                AltText = b.alt_text,
                ImageUrl = b.image_url,
                LinkUrl = b.link_url,
                BannerType = b.banner_type,
                DisplayOrder = b.display_order,
                StartDate = b.start_date,
                EndDate = b.end_date
            })
            .ToListAsync();
    }
}