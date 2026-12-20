using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;
using System.Text.RegularExpressions;

namespace ParkMitra_BE.Services;

public class AdminRefundService
{
    private static readonly Regex ReferenceRx = new(@"^[A-Za-z0-9][A-Za-z0-9\-_/ ]{4,63}$", RegexOptions.Compiled);

    private readonly ApplicationDbContext _context;
    private readonly ProfileRepository _profiles;

    public AdminRefundService(ApplicationDbContext context, ProfileRepository profiles)
    {
        _context = context;
        _profiles = profiles;
    }

    private class RefundRow
    {
        public booking_refund Refund { get; set; } = null!;
        public booking Booking { get; set; } = null!;
        public payment Payment { get; set; } = null!;
        public profile Customer { get; set; } = null!;
    }

    private IQueryable<RefundRow> RefundRows() =>
        from r in _context.booking_refunds.AsNoTracking()
        join b in _context.bookings.AsNoTracking() on r.booking_id equals b.id
        join p in _context.payments.AsNoTracking() on r.payment_id equals p.id
        join c in _context.profiles.AsNoTracking() on r.user_id equals c.user_id
        select new RefundRow { Refund = r, Booking = b, Payment = p, Customer = c };

    public async Task<AdminRefundsPageDto> GetRefundsAsync(AdminRefundsQueryDto f)
    {
        var page = AdminPaging.NormalizePage(f.Page);
        var rows = RefundRows();

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = f.Search.Trim();
            var like = $"%{term}%";
            var isRef = term.StartsWith("RF-", StringComparison.OrdinalIgnoreCase) || term.StartsWith("BK-", StringComparison.OrdinalIgnoreCase);
            var idPrefix = (isRef ? term[3..] : term).ToLowerInvariant() + "%";

            rows = rows.Where(x =>
                EF.Functions.ILike(x.Refund.payment_id.ToString(), idPrefix) ||
                EF.Functions.ILike(x.Refund.booking_id.ToString(), idPrefix) ||
                (x.Payment.razorpay_payment_id != null && EF.Functions.ILike(x.Payment.razorpay_payment_id, like)) ||
                (x.Refund.gateway_refund_id != null && EF.Functions.ILike(x.Refund.gateway_refund_id, like)) ||
                (x.Customer.full_name != null && EF.Functions.ILike(x.Customer.full_name, like)) ||
                (x.Customer.mobile_number != null && EF.Functions.ILike(x.Customer.mobile_number, like)) ||
                (x.Customer.email != null && EF.Functions.ILike(x.Customer.email, like)));
        }

        var counts = await rows
            .GroupBy(_ => 1)
            .Select(g => new AdminRefundCountsDto
            {
                All = g.Count(),
                Pending = g.Count(x => x.Refund.status == RefundStatus.pending),
                Refunded = g.Count(x => x.Refund.status == RefundStatus.refunded),
                PendingAmount = g.Sum(x => x.Refund.status == RefundStatus.pending ? x.Refund.amount : 0m)
            })
            .FirstOrDefaultAsync() ?? new AdminRefundCountsDto();

        var status = (f.Status ?? string.Empty).Trim().ToLowerInvariant();
        if (Enum.TryParse<RefundStatus>(f.Status, true, out var wanted) && Enum.IsDefined(wanted))
            rows = rows.Where(x => x.Refund.status == wanted);

        var total = await rows.CountAsync();
        var desc = string.Equals(f.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);

        var sorted = (f.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "amount" => desc ? rows.OrderByDescending(x => x.Refund.amount) : rows.OrderBy(x => x.Refund.amount),
            "customer" => desc ? rows.OrderByDescending(x => x.Customer.full_name) : rows.OrderBy(x => x.Customer.full_name),
            "status" => desc ? rows.OrderByDescending(x => x.Refund.status) : rows.OrderBy(x => x.Refund.status),
            _ => desc ? rows.OrderByDescending(x => x.Refund.requested_at) : rows.OrderBy(x => x.Refund.requested_at)
        };

        var pageRows = await sorted.ThenBy(x => x.Refund.payment_id)
            .Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize)
            .ToListAsync();

        var people = await _profiles.GetBasicsAsync(pageRows.Select(x => x.Refund.processed_by));

        return new AdminRefundsPageDto
        {
            Data = pageRows.Select(x => PayoutMapper.MapRefund(x.Refund, x.Booking, x.Payment, x.Customer, people)).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            Counts = counts
        };
    }

    public async Task<(string? Error, string? Message, AdminRefundDto? Refund)> MarkRefundedAsync(
        Guid adminId, Guid paymentId, AdminMarkRefundedRequestDto dto)
    {
        var reference = dto.Reference?.Trim();
        if (reference == null || !ReferenceRx.IsMatch(reference))
            return ("INVALID_INPUT", "Enter the Razorpay refund ID (5 to 64 letters, numbers, - _ / or spaces).", null);

        var note = dto.Note?.Trim();
        if (note is { Length: > 300 })
            return ("INVALID_INPUT", "The note must be 300 characters or fewer.", null);

        var refund = await _context.booking_refunds.FirstOrDefaultAsync(r => r.payment_id == paymentId);
        if (refund == null) return ("REFUND_NOT_FOUND", "Refund not found.", null);
        if (refund.status != RefundStatus.pending) return ("REFUND_NOT_PENDING", "This refund was already recorded.", null);

        refund.status = RefundStatus.refunded;
        refund.processed_by = adminId;
        refund.processed_at = DateTime.UtcNow;
        refund.gateway_refund_id = reference;
        refund.note = string.IsNullOrWhiteSpace(note) ? null : note;

        var payment = await _context.payments.FirstOrDefaultAsync(p => p.id == paymentId);
        if (payment != null) payment.refund_amount = refund.amount;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ("REFUND_NOT_PENDING", "This refund was just recorded by someone else. Refresh the list.", null);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return ("DUPLICATE_REFERENCE", "This refund ID is already used on another refund.", null);
        }

        var row = await RefundRows().FirstAsync(x => x.Refund.payment_id == paymentId);
        var people = await _profiles.GetBasicsAsync(new Guid?[] { row.Refund.processed_by });
        
        return (
            null, 
            null, 
            PayoutMapper.MapRefund(
                row.Refund, row.Booking, row.Payment, row.Customer, people)
        );
    }
}