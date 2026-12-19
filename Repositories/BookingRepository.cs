using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Booking;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Repositories
{
    // Repositories/BookingRepository.cs, above CancelBookingAsync():
    // TODO(POLICY): the refund amounts come from RefundPolicy. Refunds are recorded for finance to pay by hand.
    // When they should be automatic, call the Razorpay refund here (RazorpayClient.CreateRefundAsync already exists).

    public class BookingRepository
    {
        private readonly ApplicationDbContext _context;

        public BookingRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<SpaceBookingAvailabilityDto> GetAvailableSpacesForBookingAsync(
            Guid spaceId, DateOnly date, TimeOnly startTime, TimeOnly endTime, Guid? excludeBookingId = null)
        {
            var vehicleQuery = _context.bookings
                .Where(b => b.booking_date == date
                    && (b.status == BookingStatus.Pending || b.status == BookingStatus.Confirmed)
                    && b.start_time < endTime
                    && b.end_time > startTime
                    && b.vehicle_id != null);

            var slotQuery = _context.bookings
                .Where(b => b.space_id == spaceId
                    && b.booking_date == date
                    && (b.status == BookingStatus.Pending || b.status == BookingStatus.Confirmed)
                    && b.start_time < endTime
                    && b.end_time > startTime
                    && b.slot_id != null);

            if (excludeBookingId.HasValue)
            {
                vehicleQuery = vehicleQuery.Where(b => b.id != excludeBookingId.Value);
                slotQuery = slotQuery.Where(b => b.id != excludeBookingId.Value);
            }

            var bookedVehicleIds = await vehicleQuery.Select(b => b.vehicle_id!.Value).Distinct().ToListAsync();
            var bookedSlotIds = await slotQuery.Select(b => b.slot_id!.Value).Distinct().ToListAsync();

            return new SpaceBookingAvailabilityDto
            {
                BookedVehicleIds = bookedVehicleIds,
                BookedSlotIds = bookedSlotIds
            };
        }

        public async Task AddBookingWithPaymentAsync(booking newBooking, payment newPayment)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            _context.bookings.Add(newBooking);
            _context.payments.Add(newPayment);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        public Task<List<payment>> GetPaidPaymentsForBookingAsync(Guid bookingId)
        {
            var boookingAssociatedPayments = _context.payments.Where(p => p.booking_id == bookingId && p.status == PaymentStatus.Paid).ToListAsync();
            return boookingAssociatedPayments;
        }

        // Cancels the booking and records the refund(s) that are due. One save, so both happen or neither does.
        // Used by the customer cancel AND the admin cancel, so the two can never disagree.
        public async Task<decimal> CancelBookingAsync(
            booking b, List<payment> paidPayments, int refundPercent, Guid cancelledBy, bool byAdmin, string? reason)
        {
            var now = DateTime.UtcNow;

            b.status = BookingStatus.Cancelled;
            b.updated_at = now;
            b.cancelled_at = now;
            b.cancelled_by = cancelledBy;
            b.is_cancelled_by_admin = byAdmin;
            b.cancellation_reason = reason;

            var refundTotal = 0m;

            foreach (var p in paidPayments)
            {
                var amount = RefundPolicy.RefundAmount(p.total_payable ?? 0m, refundPercent);
                if (amount <= 0) continue;

                _context.booking_refunds.Add(new booking_refund
                {
                    payment_id = p.id,
                    booking_id = b.id,
                    user_id = b.user_id,
                    refund_percent = refundPercent,
                    amount = amount,
                    status = RefundStatus.pending,
                    requested_at = now
                });

                refundTotal += amount;
            }

            await _context.SaveChangesAsync();
            return refundTotal;
        }
    }
}