using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Banner.Admin;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using System.Linq.Expressions;

namespace ParkMitra_BE.Services;

public class AdminBannerService
{
    private readonly ApplicationDbContext _context;

    public AdminBannerService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AdminBannersPageDto> GetAllBannersAsync(AdminBannersQueryDto f)
    {
        var page = AdminPaging.NormalizePage(f.Page);
        var now = DateTime.UtcNow;

        var scoped = _context.banners.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var like = $"%{f.Search.Trim()}%";
            scoped = scoped.Where(b =>
                EF.Functions.ILike(b.title, like) ||
                (b.link_url != null && EF.Functions.ILike(b.link_url, like)));
        }

        var counts = await scoped
            .GroupBy(_ => 1)
            .Select(g => new AdminBannerCountsDto
            {
                All = g.Count(),
                Live = g.Count(b => b.is_active && b.start_date <= now && b.end_date >= now),
                Scheduled = g.Count(b => b.is_active && b.start_date > now),
                Hidden = g.Count(b => !b.is_active && b.end_date >= now),
                Expired = g.Count(b => b.end_date < now)
            })
            .FirstOrDefaultAsync() ?? new AdminBannerCountsDto();

        var filtered = (f.Status ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "live" => scoped.Where(b => b.is_active && b.start_date <= now && b.end_date >= now),
            "scheduled" => scoped.Where(b => b.is_active && b.start_date > now),
            "hidden" => scoped.Where(b => !b.is_active && b.end_date >= now),
            "expired" => scoped.Where(b => b.end_date < now),
            _ => scoped
        };

        var total = counts.All == 0 ? 0 : await filtered.CountAsync();

        var rows = await ApplySort(filtered, f, now)
            .ThenBy(b => b.id)                        
            .Skip(AdminPaging.Skip(page))
            .Take(AdminPaging.PageSize)
            .ToListAsync();

        var names = await GetNamesAsync(rows);

        return new AdminBannersPageDto
        {
            Data = rows.Select(b => BannersMapper.Map(b, now, names)).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            Counts = counts
        };
    }

    public async Task<(string? Error, string? Message, AdminBannerDto? Banner)> CreateAsync(Guid adminId, AdminBannerWriteDto dto)
    {
        var now = DateTime.UtcNow;

        var (error, message, v) = Validate(dto, now, defaultStart: now);
        if (error != null) return (error, message, null);

        var entity = new banner
        {
            id = Guid.NewGuid(),
            title = v!.Title,
            banner_type = v.Type,
            alt_text = v.AltText,
            image_url = v.ImageUrl,
            link_url = v.LinkUrl,
            display_order = v.Order,
            is_active = v.IsActive,
            start_date = v.Start,
            end_date = v.End,
            created_by = adminId,
            created_at = now
        };

        _context.banners.Add(entity);
        await _context.SaveChangesAsync();

        return (null, null, await ToDtoAsync(entity));
    }

    public async Task<(string? Error, string? Message, AdminBannerDto? Banner)> EditAsync(Guid adminId, Guid id, AdminBannerWriteDto dto)
    {
        var now = DateTime.UtcNow;

        var entity = await _context.banners.FirstOrDefaultAsync(b => b.id == id);
        if (entity == null) return ("BANNER_NOT_FOUND", "Banner not found.", null);

        if (entity.end_date < now)
            return ("BANNER_EXPIRED", "This banner has expired and can no longer be changed. Create a new banner instead.", null);

        var (error, message, v) = Validate(dto, now, defaultStart: entity.start_date);
        if (error != null) return (error, message, null);

        entity.title = v!.Title;
        entity.banner_type = v.Type;
        entity.alt_text = v.AltText;
        entity.image_url = v.ImageUrl;
        entity.link_url = v.LinkUrl;
        entity.display_order = v.Order;
        entity.is_active = v.IsActive;
        entity.start_date = v.Start;
        entity.end_date = v.End;
        entity.updated_by = adminId;
        entity.updated_at = now;

        await _context.SaveChangesAsync();
        return (null, null, await ToDtoAsync(entity));
    }

    public async Task<(string? Error, string? Message, AdminBannerDto? Banner)> SetStatusAsync(Guid adminId, Guid id, bool isActive)
    {
        var now = DateTime.UtcNow;

        var entity = await _context.banners.FirstOrDefaultAsync(b => b.id == id);
        if (entity == null) return ("BANNER_NOT_FOUND", "Banner not found.", null);

        if (entity.end_date < now)
            return ("BANNER_EXPIRED", "This banner has expired and can no longer be changed.", null);

        if (entity.is_active != isActive)
        {
            entity.is_active = isActive;
            entity.updated_by = adminId;
            entity.updated_at = now;
            await _context.SaveChangesAsync();
        }

        return (null, null, await ToDtoAsync(entity));
    }

    private sealed record Clean(string Title, string Type, string? AltText, string? ImageUrl, string? LinkUrl,
        int Order, bool IsActive, DateTime Start, DateTime End);

    private static (string? Error, string? Message, Clean? Value) Validate(AdminBannerWriteDto dto, DateTime now, DateTime defaultStart)
    {
        var title = dto.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length < 3 || title.Length > 200)
            return ("INVALID_INPUT", "Title must be between 3 and 200 characters.", null);

        var type = dto.BannerType?.Trim().ToLowerInvariant();
        if (type is not ("offer" or "announcement" or "maintenance"))
            return ("INVALID_INPUT", "Banner type must be offer, announcement or maintenance.", null);

        string? imageUrl = null, altText = null;
        if (type != "maintenance")
        {
            imageUrl = dto.ImageUrl?.Trim();
            altText = dto.AltText?.Trim();

            if (!IsHttpsUrl(imageUrl))
                return ("INVALID_INPUT", "A valid https image URL is required for offer and announcement banners.", null);
            if (string.IsNullOrWhiteSpace(altText) || altText.Length < 3 || altText.Length > 200)
                return ("INVALID_INPUT", "Alt text (3 to 200 characters) is required for offer and announcement banners.", null);
        }

        var link = string.IsNullOrWhiteSpace(dto.LinkUrl) ? null : dto.LinkUrl.Trim();
        if (link != null && !IsSafeLink(link))
            return ("INVALID_INPUT", "The link must be a path starting with / or a full https:// address.", null);

        if (dto.DisplayOrder < 0 || dto.DisplayOrder > 9999)
            return ("INVALID_INPUT", "Display order must be between 0 and 9999.", null);

        if (dto.EndDate == null)
            return ("INVALID_INPUT", "An end date is required.", null);

        var start = dto.StartDate?.UtcDateTime ?? defaultStart;
        var end = dto.EndDate.Value.UtcDateTime;

        if (end <= start)
            return ("INVALID_INPUT", "The end date must be after the start date.", null);
        if (end <= now)
            return ("INVALID_INPUT", "The end date must be in the future.", null);

        return (null, null, new Clean(title, type, altText, imageUrl, link, dto.DisplayOrder, dto.IsActive, start, end));
    }

    private static bool IsHttpsUrl(string? s) =>
        !string.IsNullOrWhiteSpace(s)
        && s.Length <= 2048
        && !s.Any(char.IsControl)
        && Uri.TryCreate(s, UriKind.Absolute, out var u)
        && u.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(u.UserInfo);

    private static bool IsSafeLink(string s)
    {
        if (s.Length > 2048 || s.Any(char.IsControl)) return false;

        if (s.StartsWith('/')) return !s.StartsWith("//") && !s.Contains('\\');

        return IsHttpsUrl(s);
    }

    // ===== Helpers =====

    private static IOrderedQueryable<banner> ApplySort(IQueryable<banner> q, AdminBannersQueryDto f, DateTime now)
    {
        var desc = !string.Equals(f.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);

        Expression<Func<banner, int>> rank = b =>
            b.end_date < now ? 3 : !b.is_active ? 2 : b.start_date > now ? 1 : 0;

        return (f.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "title" => desc ? q.OrderByDescending(b => b.title) : q.OrderBy(b => b.title),
            "type" => desc ? q.OrderByDescending(b => b.banner_type) : q.OrderBy(b => b.banner_type),
            "order" => desc ? q.OrderByDescending(b => b.display_order) : q.OrderBy(b => b.display_order),
            "startdate" => desc ? q.OrderByDescending(b => b.start_date) : q.OrderBy(b => b.start_date),
            "enddate" => desc ? q.OrderByDescending(b => b.end_date) : q.OrderBy(b => b.end_date),
            "status" => desc ? q.OrderByDescending(rank) : q.OrderBy(rank),
            _ => desc ? q.OrderByDescending(b => b.created_at) : q.OrderBy(b => b.created_at)
        };
    }

    private async Task<Dictionary<Guid, string?>> GetNamesAsync(IEnumerable<banner> rows)
    {
        var ids = rows.SelectMany(r => new Guid?[] { r.created_by, r.updated_by })
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();

        if (ids.Count == 0) return new Dictionary<Guid, string?>();

        return await _context.profiles.AsNoTracking()
            .Where(p => ids.Contains(p.user_id))
            .ToDictionaryAsync(p => p.user_id, p => (string?)p.full_name);
    }

    private async Task<AdminBannerDto> ToDtoAsync(banner b) =>
        BannersMapper.Map(b, DateTime.UtcNow, await GetNamesAsync(new[] { b }));
}