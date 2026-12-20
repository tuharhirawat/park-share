using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Repositories
{
    public record RevenueTotals(decimal Gbv, decimal Commission, decimal ServiceFee, decimal Gst, decimal HostPayouts, int Bookings);
    public record AmountSummary(decimal Amount, int Lines, int Hosts);
    public class PayoutLine
    {
        public Guid PaymentId { get; set; }
        public Guid BookingId { get; set; }
        public Guid HostId { get; set; }
        public decimal Base { get; set; }
        public decimal Commission { get; set; }
        public decimal Payout { get; set; }
        public DateOnly? BookingDate { get; set; }
    }

    public class HostEarningRow
    {
        public Guid SpaceId { get; set; }
        public Guid HostId { get; set; }
        public DateOnly? BookingDate { get; set; }
        public decimal Amount { get; set; }
    }

    // Repositories/RevenueRepository.cs, above UnsettledLines() and above HostEarnings():
    // TODO(POLICY): a cancelled booking earns the host nothing today. If late cancellations should pay the host
    // something, change it here and in the other one of these two methods.

    public class RevenueRepository
    {
        public const int SettlementDelayDays = 1;

        private readonly ApplicationDbContext _context;

        public RevenueRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        // Bookings up to and including this date can go into a payout today.
        public static DateOnly EligibleThroughDate() => IstMonth.TodayIst().AddDays(-SettlementDelayDays);

        private IQueryable<PayoutLine> UnsettledLines() =>
            from p in _context.payments.AsNoTracking()
            join b in _context.bookings.AsNoTracking() on p.booking_id equals b.id
            where p.status == PaymentStatus.Paid
                  && b.status == BookingStatus.Confirmed
                  && ((decimal?)p.host_payout ?? 0m) > 0m
                  && !_context.host_settlement_items.Any(i => i.payment_id == p.id)
            select new PayoutLine
            {
                PaymentId = p.id,
                BookingId = b.id,
                HostId = b.space.user_id,
                Base = (decimal?)p.base_price ?? 0m,
                Commission = (decimal?)p.host_commission ?? 0m,
                Payout = (decimal?)p.host_payout ?? 0m,
                BookingDate = b.booking_date
            };

        public IQueryable<PayoutLine> ReadyLines(DateOnly cutoff) =>
            UnsettledLines().Where(l => l.BookingDate != null && l.BookingDate <= cutoff);

        public IQueryable<PayoutLine> NotYetLines(DateOnly cutoff) =>
            UnsettledLines().Where(l => l.BookingDate == null || l.BookingDate > cutoff);

        public async Task<AmountSummary> SummariseAsync(IQueryable<PayoutLine> lines)
        {
            var r = await lines
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Amount = g.Sum(l => l.Payout),
                    Lines = g.Count(),
                    Hosts = g.Select(l => l.HostId).Distinct().Count()
                })
                .FirstOrDefaultAsync();

            return r == null ? new AmountSummary(0m, 0, 0) : new AmountSummary(r.Amount, r.Lines, r.Hosts);
        }

        public IQueryable<HostEarningRow> HostEarnings() =>
           from p in _context.payments.AsNoTracking()
           join b in _context.bookings.AsNoTracking() on p.booking_id equals b.id
           where p.status == PaymentStatus.Paid && b.status == BookingStatus.Confirmed
           select new HostEarningRow
           {
               SpaceId = b.space_id,
               HostId = b.space.user_id,
               BookingDate = b.booking_date,
               Amount = (decimal?)p.host_payout ?? 0m
           };

        public IQueryable<payment> PaidPayments(DateTime startUtc, DateTime endUtc) =>
            _context.payments.AsNoTracking()
                .Where(p => p.status == PaymentStatus.Paid && p.verified_at >= startUtc && p.verified_at < endUtc);

        public async Task<RevenueTotals> GetTotalsAsync(DateTime startUtc, DateTime endUtc)
        {
            var gbv = await PaidPayments(startUtc, endUtc).SumAsync(p => (decimal?)p.total_payable) ?? 0m;

            var kept = await (
                from p in PaidPayments(startUtc, endUtc)
                join b in _context.bookings.AsNoTracking() on p.booking_id equals b.id
                where b.status == BookingStatus.Confirmed
                select p)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Commission = g.Sum(p => (decimal?)p.host_commission) ?? 0m,
                    Fee = g.Sum(p => (decimal?)p.platform_fee) ?? 0m,
                    Gst = g.Sum(p => (decimal?)p.gst_amount) ?? 0m,
                    Payout = g.Sum(p => (decimal?)p.host_payout) ?? 0m,
                    Bookings = g.Count(p => p.payment_type == "booking")
                })
                .FirstOrDefaultAsync();

            return new RevenueTotals(gbv, kept?.Commission ?? 0m, kept?.Fee ?? 0m, kept?.Gst ?? 0m, kept?.Payout ?? 0m, kept?.Bookings ?? 0);
        }

        public async Task<decimal> GetRefundedAsync(DateTime startUtc, DateTime endUtc) =>
            await _context.booking_refunds.AsNoTracking()
                .Where(r => r.status == RefundStatus.refunded && r.processed_at >= startUtc && r.processed_at < endUtc)
                .SumAsync(r => (decimal?)r.amount) ?? 0m;
    }
}