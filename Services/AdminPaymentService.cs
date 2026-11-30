using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services
{
    public class AdminPaymentService
    {
        private readonly ApplicationDbContext _context;
        private readonly PaymentRepository _paymentRepository;

        public AdminPaymentService(
            ApplicationDbContext context,
            PaymentRepository paymentRepository)
        {
            _context = context;
            _paymentRepository = paymentRepository;
        }

        public async Task<CreatePaymentOrderResultDto> CreateAdminPaymentOrderAsync(Guid paymentId)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.id == paymentId &&
                    _context.bookings.Any(b => b.id == p.booking_id && b.is_created_by_admin));

            return await _paymentRepository.CreateOrderForPaymentAsync(payment);
        }

        public async Task<ApiResponseDto> VerifyAdminPaymentAsync(VerifyPaymentRequestDto dto)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.razorpay_order_id == dto.RazorpayOrderId &&
                    _context.bookings.Any(b => b.id == p.booking_id && b.is_created_by_admin));

            return await _paymentRepository.VerifyPaymentCoreAsync(payment, dto);
        }

        public async Task MarkAdminPaymentAbandonedAsync(Guid bookingId)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.booking_id == bookingId && p.status == PaymentStatus.Pending &&
                    _context.bookings.Any(b => b.id == p.booking_id && b.is_created_by_admin));

            await _paymentRepository.MarkAbandonedCoreAsync(payment, bookingId);
        }

        public async Task MarkAdminPaymentFailedAsync(Guid bookingId)
        {
            var payment = await _context.payments
                .FirstOrDefaultAsync(p => p.booking_id == bookingId && p.status == PaymentStatus.Pending &&
                    _context.bookings.Any(b => b.id == p.booking_id && b.is_created_by_admin));

            await _paymentRepository.MarkFailedCoreAsync(payment, bookingId);
        }
    }
}
