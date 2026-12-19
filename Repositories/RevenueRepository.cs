using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Repositories
{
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

        // What a host actually earns: their share of paid payments on confirmed bookings. Cancelled bookings earn nothing.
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
    }
}