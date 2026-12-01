using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.ParkingSpace.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using System.Linq.Expressions;

namespace ParkMitra_BE.Services;

public class AdminParkingSpaceService
{
    private static readonly string Pending = ParkingSpaceListingStatus.pending.ToString();
    private static readonly string Approved = ParkingSpaceListingStatus.approved.ToString();
    private static readonly string Rejected = ParkingSpaceListingStatus.rejected.ToString();

    private static readonly Expression<Func<parking_space, int>> StatusRank = s =>
        s.listing_status == "pending" ? 0 :
        s.listing_status == "approved" ? (s.available ? 1 : 2) : 3;

    private readonly ApplicationDbContext _context;

    public AdminParkingSpaceService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AdminSpacesPageDto> GetAllSpacesAsync(AdminSpacesQueryDto f)
    {
        var page = AdminPaging.NormalizePage(f.Page);

        var scoped = ApplySearchAndCity(_context.parking_spaces.AsNoTracking(), f);

        var counts = await scoped
            .GroupBy(_ => 1)
            .Select(g => new AdminSpaceCountsDto
            {
                All = g.Count(),
                Pending = g.Count(s => s.listing_status == Pending),
                Live = g.Count(s => s.listing_status == Approved && s.available),
                Disabled = g.Count(s => s.listing_status == Approved && !s.available),
                Rejected = g.Count(s => s.listing_status == Rejected)
            })
            .FirstOrDefaultAsync() ?? new AdminSpaceCountsDto();

        var filtered = ApplyStatus(scoped, f.Status);
        var total = await filtered.CountAsync();

        var spaces = await ApplySort(filtered, f)
            .ThenBy(s => s.id)
            .Skip(AdminPaging.Skip(page))
            .Take(AdminPaging.PageSize)
            .Include(s => s.city)
            .Include(s => s.user)
            .ToListAsync();

        var slotCounts = await GetSlotCountsAsync(spaces.Select(s => s.id).ToList());

        return new AdminSpacesPageDto
        {
            Data = spaces.Select(s => ParkingSpaceMapper.Map<AdminSpaceListItemDto>(s, slotCounts[s.id])).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            Counts = counts
        };
    }

    public async Task<List<string>> GetCitiesAssociatedToSpacesAsync()
    {
        return await _context.parking_spaces.AsNoTracking()
            .Select(s => s.city.name).Distinct().OrderBy(n => n).ToListAsync();
    }

    public async Task<AdminSpaceDetailDto?> GetSpaceDetailsByIdAsync(Guid id)
    {
        var s = await _context.parking_spaces.AsNoTracking()
            .Include(x => x.city).Include(x => x.user)
            .FirstOrDefaultAsync(x => x.id == id);
        if (s == null) return null;

        var slotCounts = await GetSlotCountsAsync(new List<Guid> { id });
        var dto = ParkingSpaceMapper.Map<AdminSpaceDetailDto>(s, slotCounts[id]);

        dto.Description = s.description;
        dto.Lat = s.lat;
        dto.Lng = s.lng;
        dto.Timezone = s.timezone;
        dto.ImageUrls = s.image_urls ?? new List<string>();
        dto.HostEmail = s.user?.email;
        dto.HostPhoneVerified = s.user?.is_phone_verified ?? false;
        dto.RejectionReason = s.rejection_reason;
        dto.DisabledReason = s.disabled_reason;
        dto.DisabledAt = s.disabled_at;

        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));   // covers every timezone
        var recent = await _context.bookings.AsNoTracking()
            .Where(b => b.space_id == id && b.status == BookingStatus.Confirmed && b.booking_date >= since)
            .ToListAsync();
        dto.UpcomingBookingsCount = recent.Count(b =>
        {
            var c = BookingStatusCalculator.Compute(b, s.timezone);
            return c == ComputedBookingStatus.Upcoming || c == ComputedBookingStatus.Active;
        });

        var items = await _context.verification_checklist_items.AsNoTracking()
            .OrderBy(i => i.sort_order).ThenBy(i => i.created_at).ToListAsync();
        var results = await _context.parking_space_verification_items.AsNoTracking()
            .Where(r => r.space_id == id).ToListAsync();
        var byItem = results.ToDictionary(r => r.item_id);

        var shown = s.listing_status == Approved
            ? items.Where(i => byItem.ContainsKey(i.id))
            : items.Where(i => i.is_active || byItem.ContainsKey(i.id));

        var userIds = new[] { s.reviewed_by, s.disabled_by }
            .Concat(results.Select(r => r.verified_by))
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        var names = await _context.profiles.AsNoTracking()
            .Where(p => userIds.Contains(p.user_id))
            .ToDictionaryAsync(p => p.user_id, p => p.full_name);

        string? NameOf(Guid? uid) => uid.HasValue && names.TryGetValue(uid.Value, out var n) ? n : null;

        dto.ReviewedByName = NameOf(s.reviewed_by);
        dto.DisabledByName = NameOf(s.disabled_by);
        dto.Checklist = shown.Select(i =>
        {
            byItem.TryGetValue(i.id, out var r);
            return new AdminChecklistStateDto
            {
                ItemId = i.id,
                Label = i.label,
                Description = i.description,
                Category = i.category,
                Mandatory = i.is_mandatory,
                Active = i.is_active,
                State = r?.state ?? "pending",
                Remark = r?.remark,
                VerifiedByName = NameOf(r?.verified_by),
                VerifiedAt = r?.verified_at
            };
        }).ToList();

        return dto;
    }

    public async Task<(string? Error, string? Message, AdminSpaceDetailDto? Space)> SaveVerificationAsync(
        Guid adminId, Guid spaceId, AdminVerificationUpdateDto dto)
    {
        var space = await _context.parking_spaces.FirstOrDefaultAsync(s => s.id == spaceId);
        if (space == null) return ("SPACE_NOT_FOUND", "Parking space not found.", null);
        if (space.listing_status != Pending)
            return ("SPACE_NOT_PENDING", "Verification can only be edited while a space is pending review.", null);

        var entries = dto.Items ?? new List<AdminVerificationEntryDto>();
        if (entries.Count == 0 || entries.Count > 100)
            return ("INVALID_INPUT", "Send between 1 and 100 checklist entries.", null);

        var itemIds = entries.Select(e => e.ItemId).Distinct().ToList();
        if (itemIds.Count != entries.Count)
            return ("INVALID_INPUT", "Each checklist item can appear only once.", null);

        var items = await _context.verification_checklist_items
            .Where(i => itemIds.Contains(i.id)).ToDictionaryAsync(i => i.id);
        if (items.Count != itemIds.Count)
            return ("INVALID_INPUT", "One or more checklist items do not exist.", null);

        var existing = await _context.parking_space_verification_items
            .Where(r => r.space_id == spaceId && itemIds.Contains(r.item_id))
            .ToDictionaryAsync(r => r.item_id);

        var now = DateTime.UtcNow;

        foreach (var e in entries)
        {
            var item = items[e.ItemId];
            var state = e.State?.Trim().ToLowerInvariant();
            var remark = e.Remark?.Trim();

            if (!item.is_active)
                return ("INVALID_INPUT", $"\"{item.label}\" is no longer an active checklist item.", null);
            if (remark is { Length: > 300 })
                return ("INVALID_INPUT", "Remarks must be 300 characters or fewer.", null);

            existing.TryGetValue(e.ItemId, out var row);

            if (state == "pending")
            {
                if (row != null) _context.parking_space_verification_items.Remove(row);
                continue;
            }

            if (state == "na")
            {
                if (item.is_mandatory)
                    return ("INVALID_INPUT", $"\"{item.label}\" is mandatory and cannot be marked N/A.", null);
                if (string.IsNullOrWhiteSpace(remark))
                    return ("INVALID_INPUT", $"A remark is required to mark \"{item.label}\" as N/A.", null);
            }
            else if (state != "verified")
            {
                return ("INVALID_INPUT", "State must be pending, verified or na.", null);
            }

            if (row == null)
            {
                row = new parking_space_verification_item { space_id = spaceId, item_id = e.ItemId };
                _context.parking_space_verification_items.Add(row);
            }
            row.state = state;
            row.remark = string.IsNullOrWhiteSpace(remark) ? null : remark;
            row.verified_by = adminId;
            row.verified_at = now;
        }

        await _context.SaveChangesAsync();
        return (null, null, await GetSpaceDetailsByIdAsync(spaceId));
    }

    public async Task<(string? Error, string? Message, AdminSpaceDetailDto? Space)>
    ReviewAsync(Guid adminId, Guid spaceId, string action, string? reason)
    {
        var space = await _context.parking_spaces
            .FirstOrDefaultAsync(s => s.id == spaceId);

        if (space == null)
            return ("SPACE_NOT_FOUND", "Parking space not found.", null);

        if (space.listing_status != Pending)
            return ("SPACE_NOT_PENDING",
                "Only spaces pending review can be reviewed.", null);

        var now = DateTime.UtcNow;

        if (action.Equals("approve", StringComparison.OrdinalIgnoreCase))
        {
            var verified = _context.parking_space_verification_items
                .Where(r => r.space_id == spaceId && r.state == "verified")
                .Select(r => r.item_id);

            var missing = await _context.verification_checklist_items
                .CountAsync(i => i.is_active && i.is_mandatory &&
                                 !verified.Contains(i.id));

            if (missing > 0)
                return ("MANDATORY_ITEMS_PENDING",
                    $"{missing} mandatory checklist item(s) are not verified yet.", null);

            space.listing_status = Approved;
            space.rejection_reason = null;
        }
        else if (action.Equals("reject", StringComparison.OrdinalIgnoreCase))
        {
            var invalid = ValidateReason(reason, out var clean);

            if (invalid != null)
                return ("INVALID_INPUT", invalid, null);

            space.listing_status = Rejected;
            space.rejection_reason = clean;
        }
        else
        {
            return ("INVALID_ACTION", "Invalid review action.", null);
        }

        space.reviewed_by = adminId;
        space.reviewed_at = now;
        space.updated_at = now;

        await _context.SaveChangesAsync();

        return (null, null, await GetSpaceDetailsByIdAsync(spaceId));
    }

    public async Task<(string? Error, string? Message, AdminSpaceDetailDto? Space)> UpdateAvailabilityAsync(
        Guid adminId, Guid spaceId, bool available, string? reason)
    {
        var space = await _context.parking_spaces
            .FirstOrDefaultAsync(s => s.id == spaceId);

        if (space == null)
            return ("SPACE_NOT_FOUND", "Parking space not found.", null);

        if (space.listing_status != Approved)
            return ("SPACE_NOT_APPROVED", "Only approved spaces can have their availability changed.", null);

        if (available)
        {
            if (!space.available)
            {
                space.available = true;
                space.disabled_reason = null;
                space.disabled_by = null;
                space.disabled_at = null;
                space.updated_at = DateTime.UtcNow;

                await _context.SaveChangesAsync();
            }
        }
        else
        {
            var invalid = ValidateReason(reason, out var clean);

            if (invalid != null)
                return ("INVALID_INPUT", invalid, null);

            if (space.available)
            {
                var now = DateTime.UtcNow;

                space.available = false;
                space.disabled_reason = clean;
                space.disabled_by = adminId;
                space.disabled_at = now;
                space.updated_at = now;

                await _context.SaveChangesAsync();
            }
        }

        return (null, null, await GetSpaceDetailsByIdAsync(spaceId));
    }

    // ===== Helpers =====

    private static IQueryable<parking_space> ApplySearchAndCity(IQueryable<parking_space> q, AdminSpacesQueryDto f)
    {
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = f.Search.Trim();
            var like = $"%{term}%";
            var idPrefix = (term.StartsWith("SP-", StringComparison.OrdinalIgnoreCase) ? term[3..] : term)
                .ToLowerInvariant() + "%";

            q = q.Where(s =>
                EF.Functions.ILike(s.id.ToString(), idPrefix) ||
                EF.Functions.ILike(s.title, like) ||
                EF.Functions.ILike(s.address, like) ||
                EF.Functions.ILike(s.city.name, like) ||
                (s.user.full_name != null && EF.Functions.ILike(s.user.full_name, like)));
        }

        if (!string.IsNullOrWhiteSpace(f.City))
        {
            var city = f.City.Trim().ToLower();
            q = q.Where(s => s.city.name.ToLower() == city);
        }

        return q;
    }

    private static IQueryable<parking_space> ApplyStatus(IQueryable<parking_space> q, string? status)
    {
        return status?.Trim().ToLowerInvariant() switch
        {
            "pending" => q.Where(s => s.listing_status == Pending),
            "live" => q.Where(s => s.listing_status == Approved && s.available),
            "disabled" => q.Where(s => s.listing_status == Approved && !s.available),
            "rejected" => q.Where(s => s.listing_status == Rejected),
            _ => q
        };
    }

    private static IOrderedQueryable<parking_space> ApplySort(IQueryable<parking_space> q, AdminSpacesQueryDto f)
    {
        var desc = !string.Equals(f.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);

        return (f.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "title" => desc ? q.OrderByDescending(s => s.title) : q.OrderBy(s => s.title),
            "host" => desc ? q.OrderByDescending(s => s.user.full_name) : q.OrderBy(s => s.user.full_name),
            "city" => desc ? q.OrderByDescending(s => s.city.name) : q.OrderBy(s => s.city.name),
            "price" => desc ? q.OrderByDescending(s => s.price_per_hour) : q.OrderBy(s => s.price_per_hour),
            "status" => desc ? q.OrderByDescending(StatusRank) : q.OrderBy(StatusRank),
            _ => desc ? q.OrderByDescending(s => s.created_at) : q.OrderBy(s => s.created_at)
        };
    }

    private async Task<Dictionary<Guid, (int Car, int Bike)>> GetSlotCountsAsync(List<Guid> ids)
    {
        var result = ids.ToDictionary(i => i, _ => (Car: 0, Bike: 0));
        if (ids.Count == 0) return result;

        var rows = await _context.parking_slots.AsNoTracking()
            .Where(sl => ids.Contains(sl.space_id) && sl.is_active)
            .GroupBy(sl => new { sl.space_id, sl.vehicle_type })
            .Select(g => new { g.Key.space_id, g.Key.vehicle_type, Count = g.Count() })
            .ToListAsync();

        foreach (var r in rows)
        {
            var cur = result[r.space_id];
            result[r.space_id] = r.vehicle_type == VehicleType.car
                ? (cur.Car + r.Count, cur.Bike)
                : (cur.Car, cur.Bike + r.Count);
        }

        return result;
    }

    private static string? ValidateReason(string? reason, out string clean)
    {
        clean = reason?.Trim() ?? string.Empty;
        if (clean.Length < 10) return "A reason of at least 10 characters is required.";
        if (clean.Length > 500) return "Reason must be 500 characters or fewer.";
        return null;
    }
}