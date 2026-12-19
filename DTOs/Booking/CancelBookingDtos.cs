namespace ParkMitra_BE.DTOs.Booking;

public class CancelPreviewDto
{
    public bool CanCancel { get; set; }
    public string? Message { get; set; }
    public double HoursBeforeStart { get; set; }
    public decimal AmountPaid { get; set; }
    public int RefundPercent { get; set; }
    public decimal RefundAmount { get; set; }
}

public class CancelBookingResultDto : ApiResponseDto
{
    public int RefundPercent { get; set; }
    public decimal RefundAmount { get; set; }
}