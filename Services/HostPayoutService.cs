using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Host;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;
using System.Text.RegularExpressions;

namespace ParkMitra_BE.Services;

public class HostPayoutService
{
    private static readonly Regex AccountRx = new(@"^\d{9,18}$", RegexOptions.Compiled);
    private static readonly Regex IfscRx = new(@"^[A-Z]{4}0[A-Z0-9]{6}$", RegexOptions.Compiled);
    private static readonly Regex PanRx = new(@"^[A-Z]{5}[0-9]{4}[A-Z]$", RegexOptions.Compiled);
    private static readonly Regex UpiRx = new(@"^[a-zA-Z0-9.\-_]{2,256}@[a-zA-Z]{2,64}$", RegexOptions.Compiled);

    private readonly ApplicationDbContext _context;
    private readonly RevenueRepository _revenue;
    private readonly FieldEncryptor _encryptor;

    public HostPayoutService(ApplicationDbContext context, RevenueRepository revenue, FieldEncryptor encryptor)
    {
        _context = context;
        _revenue = revenue;
        _encryptor = encryptor;
    }

    public async Task<HostPayoutAccountDto> GetUserAccountDetailsAsync(Guid userId)
    {
        var a = await _context.host_payout_accounts.AsNoTracking().FirstOrDefaultAsync(x => x.user_id == userId);
        return a == null ? new HostPayoutAccountDto { HasAccount = false } : HostMapper.MapHostPayoutAccount(a);
    }

    public async Task<(string? Error, string? Message, HostPayoutAccountDto? Account)> SaveAccountAsync(
        Guid userId, HostPayoutAccountRequestDto dto)
    {
        var profile = await _context.profiles.AsNoTracking().FirstOrDefaultAsync(p => p.user_id == userId);
        if (profile == null) return ("USER_NOT_FOUND", "Profile not found.", null);
        if (!profile.is_phone_verified)
            return ("PHONE_NOT_VERIFIED", "Verify your phone number before adding payout details.", null);

        var holder = dto.AccountHolder?.Trim() ?? string.Empty;
        if (holder.Length < 2 || holder.Length > 100 || holder.Any(char.IsControl))
            return ("INVALID_INPUT", "Account holder name must be 2 to 100 characters.", null);

        var ifsc = (dto.Ifsc ?? string.Empty).Trim().ToUpperInvariant();
        if (!IfscRx.IsMatch(ifsc))
            return ("INVALID_INPUT", "Enter a valid IFSC code, for example HDFC0001234.", null);

        var upi = string.IsNullOrWhiteSpace(dto.UpiId) ? null : dto.UpiId.Trim();
        if (upi != null && !UpiRx.IsMatch(upi))
            return ("INVALID_INPUT", "Enter a valid UPI ID, for example name@bank.", null);

        var existing = await _context.host_payout_accounts.FirstOrDefaultAsync(a => a.user_id == userId);

        var number = dto.AccountNumber?.Replace(" ", "").Trim();
        if (string.IsNullOrEmpty(number))
        {
            if (existing == null) return ("INVALID_INPUT", "Enter the bank account number.", null);
        }
        else if (!AccountRx.IsMatch(number))
            return ("INVALID_INPUT", "The account number must be 9 to 18 digits.", null);

        var pan = dto.Pan?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(pan))
        {
            if (existing == null) return ("INVALID_INPUT", "Enter your PAN.", null);
        }
        else if (!PanRx.IsMatch(pan))
            return ("INVALID_INPUT", "Enter a valid PAN, for example ABCDE1234F.", null);

        var now = DateTime.UtcNow;
        if (existing == null)
        {
            existing = new host_payout_account { user_id = userId, created_at = now };
            _context.host_payout_accounts.Add(existing);
        }

        existing.account_holder = holder;
        existing.ifsc = ifsc;
        existing.upi_id = upi;

        if (!string.IsNullOrEmpty(number))
        {
            existing.account_number_enc = _encryptor.Encrypt(number);
            existing.account_last4 = number[^4..];
        }
        if (!string.IsNullOrEmpty(pan))
        {
            existing.pan_enc = _encryptor.Encrypt(pan);
            existing.pan_last4 = pan[^4..];
        }
        existing.updated_at = now;

        await _context.SaveChangesAsync();
        return (null, null, HostMapper.MapHostPayoutAccount(existing));
    }

    public async Task<HostPayoutSummaryDto> GetSummaryAsync(Guid userId)
    {
        var cutoff = RevenueRepository.EligibleThroughDate();
        var ready = await _revenue.SummariseAsync(_revenue.ReadyLines(cutoff).Where(l => l.HostId == userId));
        var upcoming = await _revenue.SummariseAsync(_revenue.NotYetLines(cutoff).Where(l => l.HostId == userId));

        var states = await _context.host_settlements.AsNoTracking()
            .Where(s => s.host_id == userId)
            .GroupBy(s => s.status)
            .Select(g => new { Status = g.Key, Amount = g.Sum(s => s.payout_total), LastPaid = g.Max(s => s.paid_at) })
            .ToListAsync();

        var paid = states.FirstOrDefault(s => s.Status == PayoutStatus.paid);

        return new HostPayoutSummaryDto
        {
            HasPayoutAccount = await _context.host_payout_accounts.AnyAsync(a => a.user_id == userId),
            ReadyAmount = ready.Amount,
            UpcomingAmount = upcoming.Amount,
            InPayoutAmount = states.Where(s => s.Status is PayoutStatus.pending or PayoutStatus.onhold).Sum(s => s.Amount),
            PaidTotal = paid?.Amount ?? 0m,
            LastPaidAt = paid?.LastPaid,
            SettlementDelayDays = RevenueRepository.SettlementDelayDays,
            SupportEmail = await _context.company_settings.AsNoTracking()
                .Where(c => c.id == 1).Select(c => c.support_email).FirstOrDefaultAsync()
        };
    }

    public async Task<PagedResultDto<HostSettlementDto>> GetSettlementsAsync(Guid userId, int page)
    {
        page = AdminPaging.NormalizePage(page);

        var query = _context.host_settlements.AsNoTracking().Where(s => s.host_id == userId);
        var total = await query.CountAsync();

        var rows = await query.OrderByDescending(s => s.created_at).ThenBy(s => s.id)
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize).ToListAsync();

        return new PagedResultDto<HostSettlementDto>
        {
            Items = rows.Select(s => new HostSettlementDto
            {
                Id = s.id,
                Reference = PayoutMapper.Reference(s.id),
                Status = s.status,                       
                LinesCount = s.lines_count,
                BaseTotal = s.base_total,
                CommissionTotal = s.commission_total,
                PayoutTotal = s.payout_total,
                ThroughDate = s.through_date,
                CreatedAt = s.created_at,
                PaidAt = s.paid_at,
                PaymentMethod = s.payment_method,
                PaymentReference = s.reference
            }).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = AdminPaging.PageSize
        };
    }

    public async Task<PagedResultDto<HostSettlementItemDto>?> GetSettlementItemsAsync(Guid userId, Guid id, int page)
    {
        if (!await _context.host_settlements.AnyAsync(s => s.id == id && s.host_id == userId))
            return null;

        page = AdminPaging.NormalizePage(page);

        var query =
            from i in _context.host_settlement_items.AsNoTracking()
            where i.settlement_id == id
            join b in _context.bookings.AsNoTracking() on i.booking_id equals b.id
            join p in _context.payments.AsNoTracking() on i.payment_id equals p.id
            select new { i.booking_id, i.base_price, i.host_commission, i.host_payout, b.booking_date, b.space_title, p.payment_type };

        var total = await query.CountAsync();

        var rows = await query.OrderByDescending(x => x.booking_date).ThenBy(x => x.booking_id)
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize).ToListAsync();

        return new PagedResultDto<HostSettlementItemDto>
        {
            Items = rows.Select(r => new HostSettlementItemDto
            {
                BookingReference = PayoutMapper.BookingReference(r.booking_id),
                BookingDate = r.booking_date,
                SpaceTitle = r.space_title,
                PaymentType = r.payment_type,
                BasePrice = r.base_price,
                HostCommission = r.host_commission,
                HostPayout = r.host_payout
            }).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = AdminPaging.PageSize
        };
    }
}