using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services;

public class AdminRevenueService
{
    private const int MaxExportRows = 20000;
    private const int MaxStatementHosts = 500;

    private readonly ApplicationDbContext _context;
    private readonly RevenueRepository _revenue;
    private readonly ProfileRepository _profiles;

    public AdminRevenueService(ApplicationDbContext context, RevenueRepository revenue, ProfileRepository profiles)
    {
        _context = context;
        _revenue = revenue;
        _profiles = profiles;
    }

    public async Task<(string? Error, string? Message, AdminRevenueOverviewDto? Result)> GetOverviewAsync(string? month)
    {
        if (!IstMonth.TryParse(month, out var monthStart, out var error))
            return ("INVALID_INPUT", error!, null);

        var overview = new AdminRevenueOverviewDto
        {
            Month = monthStart.ToString("yyyy-MM"),
            GeneratedAt = DateTime.UtcNow,
            Totals = await BuildTotalsAsync(monthStart),
            Daily = await BuildDailyAsync(monthStart),
            Position = await BuildPositionAsync(monthStart)
        };

        return (null, null, overview);
    }

    private async Task<AdminRevenueTotalsDto> BuildTotalsAsync(DateTime monthStart)
    {
        var (startUtc, endUtc) = IstMonth.Range(monthStart);
        var previousStartUtc = IstMonth.Range(monthStart.AddMonths(-1)).FromUtc;

        var current = await _revenue.GetTotalsAsync(startUtc, endUtc);
        var previous = await _revenue.GetTotalsAsync(previousStartUtc, startUtc);

        return new AdminRevenueTotalsDto
        {
            Gbv = current.Gbv,
            PreviousMonthGbv = previous.Gbv,
            GbvGrowthPercent = previous.Gbv > 0 ? Math.Round((current.Gbv - previous.Gbv) / previous.Gbv * 100m, 1) : null,
            PlatformCommission = current.Commission,
            ServiceFee = current.ServiceFee,
            Gst = current.Gst,
            HostPayouts = current.HostPayouts,
            BookingsCount = current.Bookings,
            Refunded = await _revenue.GetRefundedAsync(startUtc, endUtc)
        };
    }

    private async Task<List<AdminRevenueDayDto>> BuildDailyAsync(DateTime monthStart)
    {
        var (startUtc, endUtc) = IstMonth.Range(monthStart);

        var payments = await _revenue.PaidPayments(startUtc, endUtc)
            .Select(p => new { Verified = (DateTime?)p.verified_at, p.payment_type, Total = (decimal?)p.total_payable ?? 0m })
            .ToListAsync();

        var byDay = payments
            .Where(p => p.Verified.HasValue)
            .GroupBy(p => DateOnly.FromDateTime(IstMonth.ToIst(p.Verified!.Value)))
            .ToDictionary(g => g.Key, g => g.ToList());

        var days = new List<AdminRevenueDayDto>();
        for (var i = 0; i < DateTime.DaysInMonth(monthStart.Year, monthStart.Month); i++)
        {
            var date = DateOnly.FromDateTime(monthStart.AddDays(i));
            byDay.TryGetValue(date, out var dayPayments);

            days.Add(new AdminRevenueDayDto
            {
                Date = date,
                Gbv = dayPayments?.Sum(p => p.Total) ?? 0m,
                Bookings = dayPayments?.Count(p => p.payment_type == "booking") ?? 0
            });
        }

        return days;
    }

    private async Task<AdminPayoutPositionDto> BuildPositionAsync(DateTime monthStart)
    {
        var (startUtc, endUtc) = IstMonth.Range(monthStart);
        var cutoff = RevenueRepository.EligibleThroughDate();

        var ready = await _revenue.SummariseAsync(_revenue.ReadyLines(cutoff));
        var notYet = await _revenue.SummariseAsync(_revenue.NotYetLines(cutoff));
        var payouts = _context.host_settlements.AsNoTracking();

        return new AdminPayoutPositionDto
        {
            EligibleThroughDate = cutoff,
            SettlementDelayDays = RevenueRepository.SettlementDelayDays,
            ReadyToPay = new AdminReadyToPayDto { Amount = ready.Amount, Count = ready.Lines, Hosts = ready.Hosts },
            NotYetEligible = new AdminAmountCountDto { Amount = notYet.Amount, Count = notYet.Lines },
            PendingPayouts = await SumAsync(payouts.Where(s => s.status == PayoutStatus.pending)),
            OnHoldPayouts = await SumAsync(payouts.Where(s => s.status == PayoutStatus.onhold)),
            PaidInMonth = await SumAsync(payouts.Where(s => s.status == PayoutStatus.paid && s.paid_at >= startUtc && s.paid_at < endUtc)),
            RefundsPending = await GetRefundsPendingAsync()
        };
    }

    private static async Task<AdminAmountCountDto> SumAsync(IQueryable<host_settlement> payouts)
    {
        var r = await payouts.GroupBy(_ => 1)
            .Select(g => new AdminAmountCountDto { Amount = g.Sum(s => s.payout_total), Count = g.Count() })
            .FirstOrDefaultAsync();

        return r ?? new AdminAmountCountDto();
    }

    public async Task<(string? Error, string? Message, AdminStatementDto? Statement)> GetStatementAsync(string? month)
    {
        if (!IstMonth.TryParse(month, out var monthStart, out var error))
            return ("INVALID_INPUT", error!, null);

        var (startUtc, endUtc) = IstMonth.Range(monthStart);

        var perHost = await (
            from p in _revenue.PaidPayments(startUtc, endUtc)
            join b in _context.bookings.AsNoTracking() on p.booking_id equals b.id
            where b.status == BookingStatus.Confirmed
            select new
            {
                HostId = b.space.user_id,
                p.payment_type,
                Base = (decimal?)p.base_price ?? 0m,
                Commission = (decimal?)p.host_commission ?? 0m,
                Payout = (decimal?)p.host_payout ?? 0m
            })
            .GroupBy(x => x.HostId)
            .Select(g => new
            {
                HostId = g.Key,
                Bookings = g.Count(x => x.payment_type == "booking"),
                Base = g.Sum(x => x.Base),
                Commission = g.Sum(x => x.Commission),
                Payout = g.Sum(x => x.Payout)
            })
            .OrderByDescending(x => x.Base).ThenBy(x => x.HostId)
            .Take(MaxStatementHosts + 1)
            .ToListAsync();

        var people = await _profiles.GetBasicsAsync(perHost.Select(h => (Guid?)h.HostId));
        var company = await _context.company_settings.AsNoTracking().FirstOrDefaultAsync(c => c.id == 1);

        return (null, null, new AdminStatementDto
        {
            Month = monthStart.ToString("yyyy-MM"),
            GeneratedAt = DateTime.UtcNow,
            Company = company == null ? new AdminCompanyDto { IsConfigured = false } : SettingsMapper.ToCompanyDto(company, null),
            Totals = await BuildTotalsAsync(monthStart),
            HostsTruncated = perHost.Count > MaxStatementHosts,
            Hosts = perHost.Take(MaxStatementHosts).Select(h => new AdminStatementHostDto
            {
                HostId = h.HostId,
                HostName = people.NameOf(h.HostId) ?? string.Empty,
                Bookings = h.Bookings,
                BaseTotal = h.Base,
                CommissionTotal = h.Commission,
                PayoutTotal = h.Payout
            }).ToList()
        });
    }

    public async Task<(string? Error, string? Message, byte[]? Bytes, string? FileName)> ExportMonthAsync(string? month)
    {
        if (!IstMonth.TryParse(month, out var monthStart, out var error))
            return ("INVALID_INPUT", error!, null, null);

        var (startUtc, endUtc) = IstMonth.Range(monthStart);

        var rows = await (
            from p in _revenue.PaidPayments(startUtc, endUtc)
            join b in _context.bookings.AsNoTracking() on p.booking_id equals b.id
            join h in _context.profiles.AsNoTracking() on b.space.user_id equals h.user_id
            join i in _context.host_settlement_items.AsNoTracking() on p.id equals i.payment_id into links
            from link in links.DefaultIfEmpty()
            orderby p.verified_at, p.id
            select new
            {
                p.id,
                Verified = (DateTime?)p.verified_at,
                p.payment_type,
                b.booking_date,
                b.space_city,
                b.space_title,
                Host = h.full_name,
                Base = (decimal?)p.base_price ?? 0m,
                Commission = (decimal?)p.host_commission ?? 0m,
                Fee = (decimal?)p.platform_fee ?? 0m,
                Gst = (decimal?)p.gst_amount ?? 0m,
                Payout = (decimal?)p.host_payout ?? 0m,
                Total = (decimal?)p.total_payable ?? 0m,
                p.pricing_version,
                SettlementId = link != null ? (Guid?)link.settlement_id : null,
                BookingStatus = b.status,
            })
            .Take(MaxExportRows + 1)
            .ToListAsync();

        if (rows.Count > MaxExportRows)
            return ("TOO_MANY_ROWS", $"This month has more than {MaxExportRows} payments. Ask a developer for a full export.", null, null);

        var csv = new List<string>
        {
            CsvWriter.Row("Payment ID", "Verified (IST)", "Type", "Booking status", "Booking date", "City", "Space", "Host",
                "Base price", "Commission", "Service fee", "GST", "Host payout", "Total paid", "Pricing version", "Payout")
        };

        foreach (var r in rows)
        {
            csv.Add(CsvWriter.Row(
                r.id.ToString(),
                r.Verified.HasValue ? IstMonth.ToIst(r.Verified.Value).ToString("yyyy-MM-dd HH:mm") : string.Empty,
                r.payment_type, r.BookingStatus.ToString().ToLowerInvariant(), r.booking_date?.ToString("yyyy-MM-dd"), r.space_city, r.space_title, r.Host,
                r.Base, r.Commission, r.Fee, r.Gst, r.Payout, r.Total, r.pricing_version,
                r.SettlementId.HasValue ? PayoutMapper.Reference(r.SettlementId.Value) : string.Empty));
        }

        return (null, null, CsvWriter.ToBytes(csv), $"parkmitra-revenue-{monthStart:yyyy-MM}.csv");
    }

    private async Task<AdminAmountCountDto> GetRefundsPendingAsync() =>
        await _context.booking_refunds.AsNoTracking()
            .Where(r => r.status == RefundStatus.pending)
            .GroupBy(_ => 1)
            .Select(g => new AdminAmountCountDto { Amount = g.Sum(r => r.amount), Count = g.Count() })
            .FirstOrDefaultAsync() ?? new AdminAmountCountDto();
}