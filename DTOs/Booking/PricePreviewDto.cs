namespace ParkMitra_BE.DTOs.Booking;

public class PricePreviewDto
{
    public int DurationMinutes { get; set; }
    public decimal BasePrice { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal Gst { get; set; }
    public decimal TotalPayable { get; set; }
}