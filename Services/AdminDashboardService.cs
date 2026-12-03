using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Dashboard.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;
using System.Globalization;

namespace ParkMitra_BE.Services;

public class AdminDashboardService
{
    private const string Pending = "pending";
    private const string Approved = "approved";
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    private readonly ApplicationDbContext _context;

    public AdminDashboardService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<(string? Error, string? Message, AdminDashboardDto? Dashboard)> GetDashboardAsync(string role, string? month)
    {
        var nowUtc = DateTime.UtcNow;
        var nowIst = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, Ist);
        var currentMonth = new DateTime(nowIst.Year, nowIst.Month, 1);

        var selected = currentMonth;
        if (!string.IsNullOrWhiteSpace(month))
        {
            if (!DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return ("INVALID_INPUT", "Month must be in the format yyyy-MM.", null);

            if (parsed > currentMonth)
                return ("INVALID_INPUT", "Month cannot be in the future.", null);

            if (parsed < new DateTime(2024, 1, 1))
                return ("INVALID_INPUT", "Month is too far in the past.", null);

            selected = parsed;
        }

        var r = (role ?? string.Empty).ToLowerInvariant();
        bool Can(params string[] allowed) => r == "superadmin" || allowed.Contains(r);

        var dto = new AdminDashboardDto
        {
            Month = selected.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            GeneratedAt = nowUtc
        };

        if (Can("admin", "finance")) dto.Revenue = await BuildRevenueAsync(selected);
        if (Can("admin", "operations")) dto.Operations = await BuildOperationsAsync(nowUtc);
        if (Can("admin", "operations", "fieldofficer")) dto.Verification = await BuildVerificationAsync();

        return (null, null, dto);
    }

    private async Task<AdminDashboardRevenueDto> BuildRevenueAsync(DateTime monthStartIst)
    {
        var start = ToUtc(monthStartIst);
        var end = ToUtc(monthStartIst.AddMonths(1));
        var previousStart = ToUtc(monthStartIst.AddMonths(-1));

        IQueryable<payment> Paid(DateTime from, DateTime to) =>
            _context.payments.AsNoTracking()
                .Where(p => p.status == PaymentStatus.Paid && p.verified_at >= from && p.verified_at < to);

        var totals = await Paid(start, end)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Gbv = g.Sum(p => (decimal?)p.total_payable) ?? 0m,
                Commission = g.Sum(p => (decimal?)p.host_commission) ?? 0m,
                Fee = g.Sum(p => (decimal?)p.platform_fee) ?? 0m,
                Gst = g.Sum(p => (decimal?)p.gst_amount) ?? 0m,
                Payout = g.Sum(p => (decimal?)p.host_payout) ?? 0m,
                Bookings = g.Count(p => p.payment_type == "booking") 
            })
            .FirstOrDefaultAsync();

        var previousGbv = await Paid(previousStart, start).SumAsync(p => (decimal?)p.total_payable) ?? 0m;

        var cities = await Paid(start, end)
            .Join(_context.bookings, p => p.booking_id, b => b.id,
                (p, b) => new { b.space_city, p.payment_type, p.total_payable })
            .GroupBy(x => x.space_city)
            .Select(g => new
            {
                City = g.Key,
                Bookings = g.Count(x => x.payment_type == "booking"),
                Gbv = g.Sum(x => (decimal?)x.total_payable) ?? 0m
            })
            .OrderByDescending(x => x.Gbv).ThenBy(x => x.City)
            .Take(5)
            .ToListAsync();

        var gbv = totals?.Gbv ?? 0m;

        return new AdminDashboardRevenueDto
        {
            Gbv = gbv,
            PreviousMonthGbv = previousGbv,
            GbvGrowthPercent = previousGbv > 0 ? Math.Round((gbv - previousGbv) / previousGbv * 100m, 1) : null,
            PlatformCommission = totals?.Commission ?? 0m,
            ServiceFee = totals?.Fee ?? 0m,
            Gst = totals?.Gst ?? 0m,
            HostPayouts = totals?.Payout ?? 0m,
            BookingsCount = totals?.Bookings ?? 0,
            TopCities = cities.Select(c => new AdminDashboardCityDto { City = c.City, Bookings = c.Bookings, Gbv = c.Gbv }).ToList()
        };
    }

    private async Task<AdminDashboardOperationsDto> BuildOperationsAsync(DateTime nowUtc)
    {
        var from = DateOnly.FromDateTime(nowUtc.AddDays(-1));
        var to = DateOnly.FromDateTime(nowUtc.AddDays(1));

        var candidates = await _context.bookings.AsNoTracking()
            .Where(b => b.status == BookingStatus.Confirmed && b.booking_date >= from && b.booking_date <= to)
            .Include(b => b.space)
            .ToListAsync();

        var active = candidates
            .Where(b => BookingStatusCalculator.Compute(b, b.space?.timezone) == ComputedBookingStatus.Active)
            .OrderBy(b => b.end_time).ThenBy(b => b.id)
            .ToList();

        var topIds = active.Take(5).Select(b => b.id).ToList();

        var details = await _context.bookings.AsNoTracking()
            .Where(b => topIds.Contains(b.id))
            .Include(b => b.user).Include(b => b.vehicle).Include(b => b.slot)
            .ToDictionaryAsync(b => b.id);

        var liveSpaces = _context.parking_spaces.AsNoTracking()
            .Where(s => s.listing_status == Approved && s.available);

        return new AdminDashboardOperationsDto
        {
            ParkedNowCount = active.Count,
            LiveSpaces = await liveSpaces.CountAsync(),
            TotalBays = await liveSpaces.SelectMany(s => s.parking_slots).CountAsync(sl => sl.is_active),
            ParkedNow = topIds
                .Where(details.ContainsKey)
                .Select(id => details[id])
                .Select(b => new AdminDashboardParkedItemDto
                {
                    BookingId = b.id,
                    Reference = "BK-" + b.id.ToString("N")[..8].ToUpperInvariant(),
                    VehicleNumber = b.vehicle?.registration_number,
                    VehicleType = b.vehicle_type.ToString().ToLowerInvariant(),
                    DriverName = b.user?.full_name ?? string.Empty,
                    SpaceTitle = b.space_title,
                    SpaceCity = b.space_city,
                    SlotLabel = b.slot?.label,
                    BookingDate = b.booking_date,
                    EndTime = b.end_time
                })
                .ToList()
        };
    }

    private async Task<AdminDashboardVerificationDto> BuildVerificationAsync()
    {
        var pending = _context.parking_spaces.AsNoTracking().Where(s => s.listing_status == Pending);

        var count = await pending.CountAsync();

        var rows = await pending
            .OrderBy(s => s.created_at).ThenBy(s => s.id)
            .Take(3)
            .Include(s => s.city).Include(s => s.user)
            .ToListAsync();

        var ids = rows.Select(s => s.id).ToList();

        var slotRows = ids.Count == 0
            ? new List<(Guid SpaceId, VehicleType Type, int Count)>()
            : (await _context.parking_slots.AsNoTracking()
                    .Where(sl => ids.Contains(sl.space_id) && sl.is_active)
                    .GroupBy(sl => new { sl.space_id, sl.vehicle_type })
                    .Select(g => new { g.Key.space_id, g.Key.vehicle_type, Count = g.Count() })
                    .ToListAsync())
                .Select(x => (SpaceId: x.space_id, Type: x.vehicle_type, Count: x.Count))
                .ToList();

        return new AdminDashboardVerificationDto
        {
            PendingCount = count,
            PendingSpaces = rows.Select(s => new AdminDashboardPendingSpaceDto
            {
                Id = s.id,
                Reference = "SP-" + s.id.ToString("N")[..8].ToUpperInvariant(),
                Title = s.title,
                City = s.city?.name ?? string.Empty,
                HostName = s.user?.full_name ?? string.Empty,
                CarSlots = slotRows.Where(x => x.SpaceId == s.id && x.Type == VehicleType.car).Sum(x => x.Count),
                BikeSlots = slotRows.Where(x => x.SpaceId == s.id && x.Type != VehicleType.car).Sum(x => x.Count),
                ImageUrl = (s.image_urls ?? new List<string>()).FirstOrDefault(),
                CreatedAt = s.created_at
            }).ToList()
        };
    }

    private static DateTime ToUtc(DateTime istLocal) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(istLocal, DateTimeKind.Unspecified), Ist);
}