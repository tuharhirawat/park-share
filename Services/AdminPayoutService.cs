using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;
using System.Text.RegularExpressions;

namespace ParkMitra_BE.Services;

public class AdminPayoutService
{
    private const int MaxLinesPerPayout = 5000;
    private const int MaxExcluded = 5000;
    private const int MaxSheetRows = 5000;
    private static readonly Regex ReferenceRx = new(@"\A[A-Za-z0-9][A-Za-z0-9_/\- ]{4,63}\z", RegexOptions.Compiled);

    private readonly ApplicationDbContext _context;
    private readonly RevenueRepository _revenue;
    private readonly ProfileRepository _profiles;
    private readonly FieldEncryptor _encryptor;

    public AdminPayoutService(
        ApplicationDbContext context, RevenueRepository revenue, ProfileRepository profiles, FieldEncryptor encryptor)
    {
        _context = context;
        _revenue = revenue;
        _profiles = profiles;
        _encryptor = encryptor;
    }

    public async Task<AdminHostBalancesPageDto> GetHostBalancesAsync(AdminHostBalancesQueryDto f)
    {
        var page = AdminPaging.NormalizePage(f.Page);
        var cutoff = RevenueRepository.EligibleThroughDate();

        var lines = _revenue.ReadyLines(cutoff)
            .Join(_context.profiles.AsNoTracking(), line => line.HostId, host => host.user_id,
                  (line, host) => new { line, host });

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var like = $"%{f.Search.Trim()}%";
            lines = lines.Where(x =>
                (x.host.full_name != null && EF.Functions.ILike(x.host.full_name, like)) ||
                (x.host.mobile_number != null && EF.Functions.ILike(x.host.mobile_number, like)) ||
                (x.host.email != null && EF.Functions.ILike(x.host.email, like)));
        }

        var balances = lines
            .GroupBy(x => new { x.line.HostId, x.host.full_name, x.host.mobile_number, x.host.email })
            .Select(g => new AdminHostBalanceDto
            {
                HostId = g.Key.HostId,
                HostName = g.Key.full_name ?? string.Empty,
                HostMobile = g.Key.mobile_number,
                HostEmail = g.Key.email,
                Lines = g.Count(),
                BaseTotal = g.Sum(x => x.line.Base),
                CommissionTotal = g.Sum(x => x.line.Commission),
                PayoutTotal = g.Sum(x => x.line.Payout),
                OldestBookingDate = g.Min(x => x.line.BookingDate)
            });

        var desc = !string.Equals(f.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);

        var sorted = (f.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "host" => desc ? balances.OrderByDescending(b => b.HostName) : balances.OrderBy(b => b.HostName),
            "lines" => desc ? balances.OrderByDescending(b => b.Lines) : balances.OrderBy(b => b.Lines),
            "oldest" => desc ? balances.OrderByDescending(b => b.OldestBookingDate) : balances.OrderBy(b => b.OldestBookingDate),
            _ => desc ? balances.OrderByDescending(b => b.PayoutTotal) : balances.OrderBy(b => b.PayoutTotal)
        };

        var total = await balances.CountAsync();

        var rows = await sorted.ThenBy(b => b.HostId)        
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize)
            .ToListAsync();

        var hostIds = rows.Select(r => r.HostId).ToList();
        var hostsWithAccount = await _context.host_payout_accounts
            .Where(a => hostIds.Contains(a.user_id)).Select(a => a.user_id).ToListAsync();
        foreach (var row in rows) row.HasPayoutAccount = hostsWithAccount.Contains(row.HostId);

        var ready = await _revenue.SummariseAsync(_revenue.ReadyLines(cutoff));   // the summary strip ignores the search

        return new AdminHostBalancesPageDto
        {
            Data = rows,
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            EligibleThroughDate = cutoff,
            TotalHosts = ready.Hosts,
            TotalLines = ready.Lines,
            TotalPayout = ready.Amount
        };
    }

    public async Task<(string? Error, string? Message, AdminHostLinesPageDto? Result)> GetHostLinesAsync(
        Guid hostId, DateOnly? throughDate, int page)
    {
        var eligibleThrough = RevenueRepository.EligibleThroughDate();
        if (throughDate.HasValue && throughDate.Value > eligibleThrough)
            return ("INVALID_INPUT", $"Bookings can be paid out only up to {eligibleThrough:dd/MM/yyyy}.", null);

        var host = await _context.profiles.AsNoTracking().FirstOrDefaultAsync(p => p.user_id == hostId);
        if (host == null) return ("USER_NOT_FOUND", "Host not found.", null);

        page = AdminPaging.NormalizePage(page);
        var through = throughDate ?? eligibleThrough;

        var lines = _revenue.ReadyLines(through).Where(l => l.HostId == hostId);
        var totals = await _revenue.SummariseAsync(lines);

        var rows = await (
            from l in lines
            join b in _context.bookings.AsNoTracking() on l.BookingId equals b.id
            join p in _context.payments.AsNoTracking() on l.PaymentId equals p.id
            orderby l.BookingDate, l.PaymentId                      // oldest booking first
            select new { Line = l, b.space_title, b.space_city, p.payment_type })
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize)
            .ToListAsync();

        return (null, null, new AdminHostLinesPageDto
        {
            Data = rows.Select(x => new AdminReadyLineDto
            {
                PaymentId = x.Line.PaymentId,
                BookingId = x.Line.BookingId,
                BookingReference = PayoutMapper.BookingReference(x.Line.BookingId),
                BookingDate = x.Line.BookingDate,
                SpaceTitle = x.space_title,
                SpaceCity = x.space_city,
                PaymentType = x.payment_type,
                BasePrice = x.Line.Base,
                HostCommission = x.Line.Commission,
                HostPayout = x.Line.Payout
            }).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = totals.Lines,
            TotalPages = AdminPaging.TotalPages(totals.Lines),
            HostId = hostId,
            HostName = host.full_name ?? string.Empty,
            HostMobile = host.mobile_number,
            HasPayoutAccount = await _context.host_payout_accounts.AnyAsync(a => a.user_id == hostId),
            EligibleThroughDate = eligibleThrough,
            ThroughDate = through,
            TotalLines = totals.Lines,
            TotalPayout = totals.Amount
        });
    }

    public async Task<(string? Error, string? Message, AdminCreatePayoutResultDto? Result)> CreatePayoutAsync(
        Guid adminId, AdminCreatePayoutRequestDto dto)
    {
        if (dto.HostId == Guid.Empty)
            return ("INVALID_INPUT", "Choose a host.", null);

        var eligibleThrough = RevenueRepository.EligibleThroughDate();
        if (dto.ThroughDate.HasValue && dto.ThroughDate.Value > eligibleThrough)
            return ("INVALID_INPUT", $"Bookings can be paid out only up to {eligibleThrough:dd/MM/yyyy}.", null);

        var through = dto.ThroughDate ?? eligibleThrough;

        var excluded = (dto.ExcludedPaymentIds ?? new List<Guid>()).Distinct().ToList();
        if (excluded.Count > MaxExcluded)
            return ("INVALID_INPUT", "Too many bookings are deselected. Choose a different date range instead.", null);

        if (!await _context.host_payout_accounts.AnyAsync(a => a.user_id == dto.HostId))
            return ("NO_PAYOUT_ACCOUNT", "This host has not added payout details yet.", null);

        var lines = await _revenue.ReadyLines(through)
            .Where(l => l.HostId == dto.HostId && !excluded.Contains(l.PaymentId))
            .OrderBy(l => l.PaymentId)
            .Take(MaxLinesPerPayout + 1)
            .ToListAsync();

        if (lines.Count == 0)
            return ("NO_ELIGIBLE_LINES", "No bookings are selected for this payout.", null);
        if (lines.Count > MaxLinesPerPayout)
            return ("TOO_MANY_LINES", $"A payout can hold {MaxLinesPerPayout} bookings at most. Choose an earlier date.", null);

        var total = lines.Sum(l => l.Payout);
        if (total != dto.ExpectedAmount)
            return ("PAYOUT_CHANGED", "The bookings changed while you were reviewing them. Reload the list and check it again.", null);

        var payout = new host_settlement
        {
            id = Guid.NewGuid(),
            host_id = dto.HostId,
            status = PayoutStatus.pending,
            through_date = through,
            lines_count = lines.Count,
            base_total = lines.Sum(l => l.Base),
            commission_total = lines.Sum(l => l.Commission),
            payout_total = total,
            created_by = adminId,
            created_at = DateTime.UtcNow
        };
        _context.host_settlements.Add(payout);

        foreach (var line in lines)
        {
            _context.host_settlement_items.Add(new host_settlement_item
            {
                payment_id = line.PaymentId,
                settlement_id = payout.id,
                booking_id = line.BookingId,
                base_price = line.Base,
                host_commission = line.Commission,
                host_payout = line.Payout
            });
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return ("PAYOUT_CONFLICT", "Another admin just created a payout for some of these bookings. Reload the list and try again.", null);
        }

        return (null, null, new AdminCreatePayoutResultDto
        {
            PayoutId = payout.id,
            Reference = PayoutMapper.Reference(payout.id),
            Lines = lines.Count,
            TotalPayout = total,
            ThroughDate = through
        });
    }

    public async Task<AdminPayoutsPageDto> GetPayoutsAsync(AdminPayoutsQueryDto f)
    {
        var page = AdminPaging.NormalizePage(f.Page);

        var rows = _context.host_settlements.AsNoTracking()
            .Join(_context.profiles.AsNoTracking(), s => s.host_id, h => h.user_id,
                  (s, h) => new { Payout = s, Host = h });

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = f.Search.Trim();
            var like = $"%{term}%";
            var idPrefix = (term.StartsWith("PO-", StringComparison.OrdinalIgnoreCase) ? term[3..] : term).ToLowerInvariant() + "%";

            rows = rows.Where(x =>
                EF.Functions.ILike(x.Payout.id.ToString(), idPrefix) ||
                (x.Payout.reference != null && EF.Functions.ILike(x.Payout.reference, like)) ||
                (x.Host.full_name != null && EF.Functions.ILike(x.Host.full_name, like)) ||
                (x.Host.mobile_number != null && EF.Functions.ILike(x.Host.mobile_number, like)) ||
                (x.Host.email != null && EF.Functions.ILike(x.Host.email, like)));
        }

        var counts = await rows
            .GroupBy(_ => 1)
            .Select(g => new AdminPayoutCountsDto
            {
                All = g.Count(),
                Pending = g.Count(x => x.Payout.status == PayoutStatus.pending),
                OnHold = g.Count(x => x.Payout.status == PayoutStatus.onhold),
                Paid = g.Count(x => x.Payout.status == PayoutStatus.paid),
                PendingAmount = g.Sum(x => x.Payout.status == PayoutStatus.pending ? x.Payout.payout_total : 0m)
            })
            .FirstOrDefaultAsync() ?? new AdminPayoutCountsDto();

        if (Enum.TryParse<PayoutStatus>(f.Status, true, out var wanted) && Enum.IsDefined(wanted))
            rows = rows.Where(x => x.Payout.status == wanted);

        var total = await rows.CountAsync();
        var desc = !string.Equals(f.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);

        var sorted = (f.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "host" => desc ? rows.OrderByDescending(x => x.Host.full_name) : rows.OrderBy(x => x.Host.full_name),
            "amount" => desc ? rows.OrderByDescending(x => x.Payout.payout_total) : rows.OrderBy(x => x.Payout.payout_total),
            "paidat" => desc ? rows.OrderByDescending(x => x.Payout.paid_at) : rows.OrderBy(x => x.Payout.paid_at),
            "status" => desc
                ? rows.OrderByDescending(x => x.Payout.status == PayoutStatus.pending ? 0 : x.Payout.status == PayoutStatus.onhold ? 1 : 2)
                : rows.OrderBy(x => x.Payout.status == PayoutStatus.pending ? 0 : x.Payout.status == PayoutStatus.onhold ? 1 : 2),
            _ => desc ? rows.OrderByDescending(x => x.Payout.created_at) : rows.OrderBy(x => x.Payout.created_at)
        };

        var pageRows = await sorted.ThenBy(x => x.Payout.id)   // stable paging
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize)
            .ToListAsync();

        return new AdminPayoutsPageDto
        {
            Data = pageRows.Select(x => PayoutMapper.MapPayout<AdminPayoutListItemDto>(x.Payout, x.Host.full_name, x.Host.mobile_number)).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            Counts = counts
        };
    }

    public async Task<AdminPayoutDetailDto?> GetPayoutAsync(Guid id)
    {
        var s = await _context.host_settlements.AsNoTracking().FirstOrDefaultAsync(x => x.id == id);
        if (s == null) return null;

        var people = await _profiles.GetBasicsAsync(
            new Guid?[] { s.host_id, s.created_by, s.paid_by, s.held_by, s.released_by });
        people.TryGetValue(s.host_id, out var host);

        var accountUpdatedAt = await _context.host_payout_accounts.AsNoTracking()
            .Where(a => a.user_id == s.host_id)
            .Select(a => (DateTime?)a.updated_at)
            .FirstOrDefaultAsync();

        var dto = PayoutMapper.MapPayout<AdminPayoutDetailDto>(s, host?.FullName, host?.Mobile);
        dto.HostEmail = host?.Email;
        dto.BaseTotal = s.base_total;
        dto.CommissionTotal = s.commission_total;
        dto.Note = s.note;
        dto.CreatedByName = people.NameOf(s.created_by);
        dto.PaidByName = people.NameOf(s.paid_by);
        dto.HeldByName = people.NameOf(s.held_by);
        dto.ReleasedAt = s.released_at;
        dto.ReleasedByName = people.NameOf(s.released_by);
        dto.HasPayoutAccount = accountUpdatedAt != null;
        dto.AccountUpdatedAt = accountUpdatedAt;
        return dto;
    }

    public async Task<AdminPagedDto<AdminPayoutItemDto>?> GetPayoutItemsAsync(Guid id, int page)
    {
        if (!await _context.host_settlements.AnyAsync(s => s.id == id)) return null;

        page = AdminPaging.NormalizePage(page);

        var query =
            from i in _context.host_settlement_items.AsNoTracking()
            where i.settlement_id == id
            join b in _context.bookings.AsNoTracking() on i.booking_id equals b.id
            join p in _context.payments.AsNoTracking() on i.payment_id equals p.id
            select new { i, b, p.payment_type };

        var total = await query.CountAsync();

        var rows = await query
            .OrderByDescending(x => x.b.booking_date).ThenBy(x => x.i.payment_id)
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize)
            .ToListAsync();

        var items = rows.Select(x => new AdminPayoutItemDto
        {
            PaymentId = x.i.payment_id,
            BookingId = x.i.booking_id,
            BookingReference = PayoutMapper.BookingReference(x.i.booking_id),
            BookingDate = x.b.booking_date,
            SpaceTitle = x.b.space_title,
            SpaceCity = x.b.space_city,
            PaymentType = x.payment_type,
            BasePrice = x.i.base_price,
            HostCommission = x.i.host_commission,
            HostPayout = x.i.host_payout
        }).ToList();

        return new AdminPagedDto<AdminPayoutItemDto>
        {
            Data = items,
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total)
        };
    }

    public async Task<(string? Error, string? Message, AdminPayoutDetailDto? Payout)> MarkPaidAsync(
        Guid adminId, Guid id, AdminMarkPaidRequestDto dto)
    {
        var method = dto.PaymentMethod?.Trim().ToLowerInvariant();
        if (method is not ("bank_transfer" or "upi" or "other"))
            return ("INVALID_INPUT", "Payment method must be bank_transfer, upi or other.", null);

        var reference = dto.PaymentReference?.Trim();
        if (reference == null || !ReferenceRx.IsMatch(reference))
            return ("INVALID_INPUT", "Enter the bank or UPI reference (5 to 64 letters, numbers, - _ / or spaces).", null);

        var note = dto.PaymentNote?.Trim();
        if (note is { Length: > 300 })
            return ("INVALID_INPUT", "The note must be 300 characters or fewer.", null);

        var payout = await _context.host_settlements.FirstOrDefaultAsync(x => x.id == id);
        if (payout == null) return ("PAYOUT_NOT_FOUND", "Payout not found.", null);
        if (payout.status == PayoutStatus.onhold) return ("PAYOUT_ON_HOLD", "This payout is on hold. Release the hold before marking it as paid.", null);
        if (payout.status != PayoutStatus.pending) return ("PAYOUT_NOT_PENDING", "Only pending payouts can be marked as paid.", null);

        payout.status = PayoutStatus.paid;
        payout.paid_by = adminId;
        payout.paid_at = DateTime.UtcNow;
        payout.payment_method = method;
        payout.reference = reference;
        payout.note = string.IsNullOrWhiteSpace(note) ? null : note;

        var (saveError, saveMessage) = await SaveAsync();
        return saveError != null ? (saveError, saveMessage, null) : (null, null, await GetPayoutAsync(id));
    }

    public async Task<(string? Error, string? Message, AdminPayoutDetailDto? Payout)> HoldAsync(
        Guid adminId, Guid id, string? reason)
    {
        var clean = reason?.Trim() ?? string.Empty;
        if (clean.Length < 10 || clean.Length > 500)
            return ("INVALID_INPUT", "A reason of 10 to 500 characters is required.", null);

        var payout = await _context.host_settlements.FirstOrDefaultAsync(x => x.id == id);
        if (payout == null) return ("PAYOUT_NOT_FOUND", "Payout not found.", null);
        if (payout.status == PayoutStatus.onhold) return (null, null, await GetPayoutAsync(id));   // safe to retry
        if (payout.status != PayoutStatus.pending) return ("PAYOUT_NOT_PENDING", "Only pending payouts can be put on hold.", null);

        payout.status = PayoutStatus.onhold;
        payout.hold_reason = clean;
        payout.held_by = adminId;
        payout.held_at = DateTime.UtcNow;
        payout.released_by = null;
        payout.released_at = null;

        var (saveError, saveMessage) = await SaveAsync();
        return saveError != null ? (saveError, saveMessage, null) : (null, null, await GetPayoutAsync(id));
    }

    public async Task<(string? Error, string? Message, AdminPayoutDetailDto? Payout)> ReleaseAsync(Guid adminId, Guid id)
    {
        var payout = await _context.host_settlements.FirstOrDefaultAsync(x => x.id == id);
        if (payout == null) return ("PAYOUT_NOT_FOUND", "Payout not found.", null);
        if (payout.status == PayoutStatus.pending) return (null, null, await GetPayoutAsync(id));   // safe to retry
        if (payout.status != PayoutStatus.onhold) return ("PAYOUT_NOT_ON_HOLD", "Only payouts on hold can be released.", null);

        payout.status = PayoutStatus.pending;
        payout.released_by = adminId;
        payout.released_at = DateTime.UtcNow;

        var (saveError, saveMessage) = await SaveAsync();
        return saveError != null ? (saveError, saveMessage, null) : (null, null, await GetPayoutAsync(id));
    }

    public async Task<(string? Error, string? Message, AdminPayoutAccountDto? Account)> GetPayoutAccountAsync(Guid adminId, Guid id)
    {
        var payout = await _context.host_settlements.AsNoTracking().FirstOrDefaultAsync(x => x.id == id);
        if (payout == null) return ("PAYOUT_NOT_FOUND", "Payout not found.", null);
        if (payout.status is not (PayoutStatus.pending or PayoutStatus.onhold))
            return ("PAYOUT_NOT_PENDING", "Bank details are only shown for payouts that still need to be paid.", null);

        var account = await _context.host_payout_accounts.AsNoTracking().FirstOrDefaultAsync(a => a.user_id == payout.host_id);
        if (account == null) return ("NO_PAYOUT_ACCOUNT", "This host has not added payout details.", null);

        _context.host_payout_account_views.Add(new host_payout_account_view
        {
            host_id = payout.host_id,
            viewed_by = adminId,
            settlement_id = id,
            viewed_at = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        return (null, null, new AdminPayoutAccountDto
        {
            HostId = payout.host_id,
            AccountHolder = account.account_holder,
            AccountNumber = _encryptor.Decrypt(account.account_number_enc),
            Ifsc = account.ifsc,
            UpiId = account.upi_id,
            PanMasked = "••••••" + account.pan_last4,
            UpdatedAt = account.updated_at
        });
    }

    public async Task<(string? Error, string? Message, byte[]? Bytes, string? FileName)> ExportPendingSheetAsync()
    {
        var payouts = await _context.host_settlements.AsNoTracking()
            .Where(s => s.status == PayoutStatus.pending)
            .OrderBy(s => s.created_at).ThenBy(s => s.id)
            .Take(MaxSheetRows + 1)
            .ToListAsync();

        if (payouts.Count > MaxSheetRows)
            return ("TOO_MANY_ROWS", $"More than {MaxSheetRows} payouts are pending. Mark some as paid first.", null, null);

        var people = await _profiles.GetBasicsAsync(payouts.Select(p => (Guid?)p.host_id));

        var csv = new List<string>
        {
            CsvWriter.Row("Payout", "Host", "Mobile", "Email", "Payments", "Amount (INR)", "Bookings up to", "Created (IST)")
        };

        foreach (var p in payouts)
        {
            people.TryGetValue(p.host_id, out var host);
            csv.Add(CsvWriter.Row(
                PayoutMapper.Reference(p.id), host?.FullName, host?.Mobile, host?.Email,
                p.lines_count, p.payout_total, p.through_date.ToString("yyyy-MM-dd"),
                IstMonth.ToIst(p.created_at).ToString("yyyy-MM-dd HH:mm")));
        }

        return (null, null, CsvWriter.ToBytes(csv), $"parkmitra-pending-payouts-{IstMonth.TodayIst():yyyy-MM-dd}.csv");
    }

    // ===== helper =====

    private async Task<(string? Error, string? Message)> SaveAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
            return (null, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ("PAYOUT_CHANGED", "This payout was just changed by someone else. Refresh and check its status.");
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return ("DUPLICATE_REFERENCE", "This reference is already used on another paid payout.");
        }
    }
}