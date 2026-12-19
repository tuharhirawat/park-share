using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Infrastructure.Clients;
using ParkMitra_BE.Models;
using ParkMitra_BE.Services;
using System.Text.Json;

namespace ParkMitra_BE.Repositories
{
    public class PaymentRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaymentGatewayClient _paymentGatewayClient;
        private readonly BookingRepository _bookingRepository;

        public PaymentRepository(ApplicationDbContext context, IPaymentGatewayClient paymentGatewayClient, BookingRepository bookingRepository)
        {
            _context = context;
            _paymentGatewayClient = paymentGatewayClient;
            _bookingRepository = bookingRepository;
        }

        public async Task<CreatePaymentOrderResultDto> CreateOrderForPaymentAsync(payment? payment)
        {
            if (payment == null || payment.total_payable == null)
                return new CreatePaymentOrderResultDto { Success = false, Message = "Booking not found." };

            if (payment.status != PaymentStatus.Pending)
                return new CreatePaymentOrderResultDto { Success = false, Message = "This booking is not awaiting payment." };

            var amountInPaise = (int)Math.Round(payment.total_payable.Value * 100, MidpointRounding.AwayFromZero);
            var receipt = $"pay_{payment.id.ToString("N")[..8]}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

            var response = await _paymentGatewayClient.CreateOrderAsync(
                amountInPaise, "INR", receipt,
                new { payment_id = payment.id, booking_id = payment.booking_id, user_id = payment.user_id });

            if (!response.IsSuccessStatusCode)
                return new CreatePaymentOrderResultDto { Success = false, Message = "Failed to create payment order." };

            var body = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            var orderId = doc.RootElement.GetProperty("id").GetString();

            payment.razorpay_order_id = orderId;
            payment.order_created_at = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return new CreatePaymentOrderResultDto
            {
                Success = true,
                OrderId = orderId,
                KeyId = _paymentGatewayClient.KeyId,
                AmountInPaise = amountInPaise
            };
        }

        public async Task<ApiResponseDto> VerifyPaymentCoreAsync(payment? payment, VerifyPaymentRequestDto dto)
        {
            if (payment == null)
                return new ApiResponseDto { Success = false, Message = "Payment record not found." };

            if (payment.status == PaymentStatus.Paid)
                return new ApiResponseDto { Success = true, Message = "Already confirmed." };

            if (!_paymentGatewayClient.VerifySignature(dto.RazorpayOrderId, dto.RazorpayPaymentId, dto.RazorpaySignature))
            {
                payment.status = PaymentStatus.Failed;
                payment.failure_reason = "signature_mismatch";
                await _context.SaveChangesAsync();
                return new ApiResponseDto { Success = false, Message = "Payment verification failed." };
            }

            if (payment.payment_type == "booking")
            {
                var bookingEntity = await _context.bookings.FirstOrDefaultAsync(b => b.id == payment.booking_id);
                if (bookingEntity?.booking_date == null || bookingEntity.start_time == null || bookingEntity.end_time == null)
                    return new ApiResponseDto { Success = false, Message = "Booking not found." };

                return await CompletePaymentAsync(payment, bookingEntity, dto.RazorpayPaymentId);
            }

            // reschedule / future extension: just mark paid; the booking change happens in ConfirmReschedule
            payment.status = PaymentStatus.Paid;
            payment.razorpay_payment_id = dto.RazorpayPaymentId;
            payment.payment_stage = "completed";
            payment.verified_at = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return new ApiResponseDto { Success = true, Message = "Payment confirmed. Applying change..." };
        }

        public async Task MarkAbandonedCoreAsync(payment? payment, Guid bookingId)
        {
            if (payment == null) return;

            payment.status = PaymentStatus.Abandoned;
            payment.failure_reason = "user_closed_payment_modal";

            var bookingEntity = await _context.bookings
                .FirstOrDefaultAsync(b => b.id == bookingId && b.status == BookingStatus.Pending);

            if (bookingEntity != null)
            {
                bookingEntity.status = BookingStatus.PaymentAbandoned;
                bookingEntity.updated_at = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
        }

        public async Task MarkFailedCoreAsync(payment? payment, Guid bookingId)
        {
            if (payment == null) return;

            payment.status = PaymentStatus.Failed;
            payment.failure_reason = "gateway_failure";

            var bookingEntity = await _context.bookings
                .FirstOrDefaultAsync(b => b.id == bookingId && b.status == BookingStatus.Pending);

            if (bookingEntity != null)
            {
                bookingEntity.status = BookingStatus.PaymentFailed;
                bookingEntity.updated_at = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
        }

        public async Task<ApiResponseDto> CompletePaymentAsync(
            payment payment,
            booking bookingEntity,
            string razorpayPaymentId)
        {
            // Already processed. Safe to call twice: the customer's browser and the Razorpay webhook can both arrive.
            if (payment.status == PaymentStatus.Paid)
            {
                return bookingEntity.status == BookingStatus.Confirmed
                    ? new ApiResponseDto { Success = true, Message = "Payment already processed." }
                    : new ApiResponseDto
                    {
                        Success = false,
                        ErrorCode = "BOOKING_NOT_CONFIRMED",
                        Message = "This booking could not be confirmed. Your payment will be refunded."
                    };
            }

            // Re-check capacity — the slot/vehicle may have been taken by someone else
            // while this payment was in progress. Exclude this booking's own pending row.
            var availability = await _bookingRepository.GetAvailableSpacesForBookingAsync(
                bookingEntity.space_id,
                bookingEntity.booking_date!.Value,
                bookingEntity.start_time!.Value,
                bookingEntity.end_time!.Value,
                excludeBookingId: bookingEntity.id);

            var vehicleConflict = bookingEntity.vehicle_id.HasValue
                && availability.BookedVehicleIds.Contains(bookingEntity.vehicle_id.Value);

            var slotConflict = bookingEntity.slot_id.HasValue
                && availability.BookedSlotIds.Contains(bookingEntity.slot_id.Value);

            if (vehicleConflict || slotConflict)
            {
                // Someone else took the slot first. The customer gets everything back.
                var refundResponse = await _paymentGatewayClient.CreateRefundAsync(razorpayPaymentId);

                payment.razorpay_payment_id = razorpayPaymentId;
                payment.verified_at = DateTime.UtcNow;
                payment.failure_reason = vehicleConflict ? "vehicle_conflict" : "slot_conflict";

                if (refundResponse.IsSuccessStatusCode)
                {
                    payment.status = PaymentStatus.Refunded;
                    payment.refund_amount = payment.total_payable;
                }
                else
                {
                    // Razorpay did not accept the refund: keep the payment as Paid and put the full amount in finance's queue.
                    payment.status = PaymentStatus.Paid;

                    if ((payment.total_payable ?? 0m) > 0m)
                    {
                        _context.booking_refunds.Add(new booking_refund
                        {
                            payment_id = payment.id,
                            booking_id = bookingEntity.id,
                            user_id = bookingEntity.user_id,
                            refund_percent = 100,
                            amount = payment.total_payable!.Value,
                            status = RefundStatus.pending,
                            requested_at = DateTime.UtcNow
                        });
                    }
                }

                bookingEntity.status = BookingStatus.Cancelled;
                bookingEntity.updated_at = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return new ApiResponseDto
                {
                    Success = false,
                    ErrorCode = vehicleConflict ? "VEHICLE_CONFLICT" : "SLOT_CONFLICT",
                    Message = "This was booked by someone else. Your payment will be refunded."
                };
            }

            payment.status = PaymentStatus.Paid;
            payment.razorpay_payment_id = razorpayPaymentId;
            payment.payment_stage = "completed";
            payment.failure_reason = null;
            payment.verified_at = DateTime.UtcNow;

            bookingEntity.status = BookingStatus.Confirmed;
            bookingEntity.updated_at = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return new ApiResponseDto
            {
                Success = true,
                Message = "Booking confirmed!"
            };
        }
    }
}
