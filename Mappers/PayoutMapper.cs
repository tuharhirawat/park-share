using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Mappers
{
    public static class PayoutMapper
    {
        public static string Reference(Guid id) => "PO-" + id.ToString("N")[..8].ToUpperInvariant();
        
        public static string BookingReference(Guid id) => "BK-" + id.ToString("N")[..8].ToUpperInvariant();

        public static T MapPayout<T>(host_settlement s, string? hostName, string? hostMobile) where T : AdminPayoutListItemDto, new() => new T
        {
            Id = s.id,
            Reference = Reference(s.id),
            Status = s.status,
            HostId = s.host_id,
            HostName = hostName ?? string.Empty,
            HostMobile = hostMobile,
            LinesCount = s.lines_count,
            PayoutTotal = s.payout_total,
            ThroughDate = s.through_date,
            CreatedAt = s.created_at,
            PaidAt = s.paid_at,
            PaymentMethod = s.payment_method,
            PaymentReference = s.reference,
            HoldReason = s.hold_reason,
            HeldAt = s.held_at,
        };

        public static AdminRefundDto MapRefund(
            booking_refund refund,
            booking booking,
            payment payment,
            profile customer,
            Dictionary<Guid, ProfileBasic> people)
        {
            return new AdminRefundDto
            {
                PaymentId = refund.payment_id,
                Reference = "RF-" + refund.payment_id.ToString("N")[..8].ToUpperInvariant(),
                Status = refund.status,
                BookingId = booking.id,
                BookingReference = BookingReference(booking.id),
                CustomerId = customer.user_id,
                CustomerName = customer.full_name ?? string.Empty,
                CustomerMobile = customer.mobile_number,
                CustomerEmail = customer.email,
                SpaceTitle = booking.space_title,
                RefundPercent = refund.refund_percent,
                AmountPaid = payment.total_payable ?? 0m,
                Amount = refund.amount,
                RazorpayPaymentId = payment.razorpay_payment_id,
                CancelledByAdmin = booking.is_cancelled_by_admin,
                CancellationReason = booking.cancellation_reason,
                RequestedAt = refund.requested_at,
                ProcessedAt = refund.processed_at,
                ProcessedByName = people.NameOf(refund.processed_by),
                GatewayRefundId = refund.gateway_refund_id,
                Note = refund.note
            };
        }
    }
}