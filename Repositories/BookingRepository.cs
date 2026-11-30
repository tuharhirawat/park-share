using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Booking;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Repositories
{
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
    }
}