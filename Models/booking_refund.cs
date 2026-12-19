using ParkMitra_BE.Enums;

namespace ParkMitra_BE.Models;

public partial class booking_refund
{
    public Guid payment_id { get; set; }
    public Guid booking_id { get; set; }
    public Guid user_id { get; set; }
    public int refund_percent { get; set; }
    public decimal amount { get; set; }
    public RefundStatus status { get; set; }
    public DateTime requested_at { get; set; }
    public Guid? processed_by { get; set; }
    public DateTime? processed_at { get; set; }
    public string? gateway_refund_id { get; set; }
    public string? note { get; set; }
}