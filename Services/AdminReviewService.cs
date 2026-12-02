using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Review.Admin;
using ParkMitra_BE.Helpers;

namespace ParkMitra_BE.Services;

public class AdminReviewService
{
    private readonly ApplicationDbContext _context;

    public AdminReviewService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AdminSpaceReviewsPageDto?> GetSpaceReviewsBySpaceIdAsync(Guid spaceId, int page)
    {
        if (!await _context.parking_spaces.AnyAsync(s => s.id == spaceId)) return null;

        page = AdminPaging.NormalizePage(page);

        var query = _context.reviews.AsNoTracking().Where(r => r.space_id == spaceId);

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new AdminSpaceReviewSummaryDto
            {
                ReviewCount = g.Count(),
                AverageRating = (decimal?)g.Average(r => (double)r.rating),
                FiveStar = g.Count(r => r.rating == 5),
                FourStar = g.Count(r => r.rating == 4),
                ThreeStar = g.Count(r => r.rating == 3),
                TwoStar = g.Count(r => r.rating == 2),
                OneStar = g.Count(r => r.rating == 1),
                LatestReviewAt = g.Max(r => (DateTime?)r.updated_at)
            })
            .FirstOrDefaultAsync() ?? new AdminSpaceReviewSummaryDto();

        if (summary.AverageRating.HasValue)
            summary.AverageRating = Math.Round(summary.AverageRating.Value, 1);

        var total = summary.ReviewCount;

        var rows = await query
            .OrderByDescending(r => r.updated_at)
            .ThenBy(r => r.id)                       // stable paging
            .Skip(AdminPaging.Skip(page))
            .Take(AdminPaging.PageSize)
            .Select(r => new
            {
                r.id,
                r.user_id,
                r.booking_id,
                r.rating,
                r.review_text,
                r.created_at,
                r.updated_at
            })
            .ToListAsync();

        var userIds = rows.Select(r => r.user_id).Distinct().ToList();
        var names = await _context.profiles.AsNoTracking()
            .Where(p => userIds.Contains(p.user_id))
            .ToDictionaryAsync(p => p.user_id, p => p.full_name);

        return new AdminSpaceReviewsPageDto
        {
            Data = rows.Select(r => new AdminSpaceReviewDto
            {
                Id = r.id,
                UserId = r.user_id,
                ReviewerName = names.TryGetValue(r.user_id, out var n) && !string.IsNullOrWhiteSpace(n) ? n : "ParkMitra user",
                BookingId = r.booking_id,
                Rating = r.rating,
                ReviewText = r.review_text,
                CreatedAt = r.created_at,
                UpdatedAt = r.updated_at,
                IsEdited = (r.updated_at - r.created_at).TotalSeconds > 2
            }).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            Summary = summary
        };
    }
}