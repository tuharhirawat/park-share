using ParkMitra_BE.DTOs.Booking;
using ParkMitra_BE.DTOs.Booking.Admin;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Mappers
{
    public class BookingMapper
    {
        public static T MapBooking<T>(booking b, ComputedBookingStatus status) where T : AdminBookingListItemDto, new() => new T
        {
            Id = b.id,
            Reference = "BK-" + b.id.ToString("N")[..8].ToUpperInvariant(),
            Status = status,
            BookingDate = b.booking_date,
            StartTime = b.start_time,
            EndTime = b.end_time,
            DurationMinutes = b.duration_minutes,
            DriverId = b.user_id,
            DriverName = b.user?.full_name ?? string.Empty,
            DriverMobile = b.user?.mobile_number,
            VehicleNumber = b.vehicle?.registration_number,
            VehicleType = b.vehicle_type.ToString().ToLowerInvariant(),
            SpaceId = b.space_id,
            SpaceTitle = b.space_title,
            SpaceCity = b.space_city,
            OwnerId = b.space?.user_id,
            OwnerName = b.space?.user?.full_name,
            SlotLabel = b.slot?.label,
            TotalAmount = b.total_price,
            CreatedAt = b.created_at,
            IsCreatedByAdmin = b.is_created_by_admin
        };

        public static (booking Booking, payment Payment) MapCreateBooking(
           Guid userId,
           parking_space space,
           CreateBookingRequestDto dto,
           int durationMinutes,
           PricingResultDto pricing,
           string paymentGateway,
           bool isCreatedByAdmin)
        {
            var bookingId = Guid.NewGuid();

            var newBooking = new booking
            {
                id = bookingId,
                user_id = userId,
                space_id = space.id,
                space_title = space.title,
                space_address = space.address,
                space_city = space.city.name,
                total_price = pricing.TotalPayable,
                status = BookingStatus.Pending,
                created_at = DateTime.UtcNow,
                is_created_by_admin = isCreatedByAdmin,
                updated_at = DateTime.UtcNow,
                booking_date = dto.BookingDate,
                start_time = dto.StartTime,
                end_time = dto.EndTime,
                vehicle_type = dto.VehicleType,
                vehicle_id = dto.VehicleId,
                slot_id = dto.SlotId,
                original_duration_minutes = durationMinutes,
                has_used_free_extension = false,
                free_extension_minutes_used = 0,
                duration_minutes = durationMinutes
            };

            var newPayment = new payment
            {
                id = Guid.NewGuid(),
                booking_id = bookingId,
                user_id = userId,
                amount = pricing.TotalPayable,
                currency = "INR",
                status = PaymentStatus.Pending,
                payment_type = "booking",
                base_price = pricing.BasePrice,
                host_payout = pricing.HostPayout,
                host_commission = pricing.HostCommission,
                platform_fee = pricing.ServiceFee,
                gst_amount = pricing.Gst,
                total_payable = pricing.TotalPayable,
                pricing_version = pricing.Version,
                payment_stage = "initiated",
                gateway_name = paymentGateway,
                created_at = DateTime.UtcNow
            };

            return (newBooking, newPayment);
        }

        public static ComputedBookingStatus ToAdminStatus(booking b, bool refundPaidBack)
        {
            var status = BookingStatusCalculator.Compute(b, b.space?.timezone);
            return status == ComputedBookingStatus.Cancelled && refundPaidBack ? ComputedBookingStatus.Refunded : status;
        }
    }
}
