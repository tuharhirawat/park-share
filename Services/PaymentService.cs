using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Models;
using System.Text.Json;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services
{
    public class PaymentService
    {
        private readonly ApplicationDbContext _context;
        private readonly PaymentRepository _paymentRepository;

        public PaymentService(
            ApplicationDbContext context,
            PaymentRepository paymentRepository)
        {
            _context = context;
            _paymentRepository = paymentRepository;
        }

        public async Task<CreatePaymentOrderResultDto> CreatePaymentOrderAsync(Guid userId, Guid paymentId)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.id == paymentId && p.user_id == userId);

            return await _paymentRepository.CreateOrderForPaymentAsync(payment);
        }

        public async Task<ApiResponseDto> VerifyPaymentAsync(Guid userId, VerifyPaymentRequestDto dto)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.razorpay_order_id == dto.RazorpayOrderId && p.user_id == userId);

            return await _paymentRepository.VerifyPaymentCoreAsync(payment, dto);
        }

        public async Task SyncPaymentStatusFromGatewayAsync(string requestBody)
        {
            using var document = JsonDocument.Parse(requestBody);

            var root = document.RootElement;

            var eventName = root.GetProperty("event").GetString();

            if (eventName != "payment.captured")
                return;

            var paymentEntity = root
                .GetProperty("payload")
                .GetProperty("payment")
                .GetProperty("entity");

            var razorpayOrderId = paymentEntity
                .GetProperty("order_id")
                .GetString();

            var razorpayPaymentId = paymentEntity
                .GetProperty("id")
                .GetString();

            if (string.IsNullOrWhiteSpace(razorpayOrderId) ||
                string.IsNullOrWhiteSpace(razorpayPaymentId))
            {
                return;
            }

            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.razorpay_order_id == razorpayOrderId);

            if (payment == null)
                return;

            if (payment.status == PaymentStatus.Paid)
                return;

            var booking = await _context.bookings
                .FirstOrDefaultAsync(b => b.id == payment.booking_id);

            if (booking == null)
                return;

            await _paymentRepository.CompletePaymentAsync(
                payment,
                booking,
                razorpayPaymentId);
        }

        public async Task MarkPaymentAbandonedAsync(Guid userId, Guid bookingId)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.booking_id == bookingId && p.user_id == userId && p.status == PaymentStatus.Pending);

            await _paymentRepository.MarkAbandonedCoreAsync(payment, bookingId);
        }

        public async Task MarkPaymentFailedAsync(Guid userId, Guid bookingId)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.booking_id == bookingId && p.user_id == userId && p.status == PaymentStatus.Pending);

            await _paymentRepository.MarkFailedCoreAsync(payment, bookingId);
        }
    }
}