using ParkMitra_BE.Enums;

namespace ParkMitra_BE.DTOs.Booking.Admin;

public class AdminCreateBookingRequestDto
{
    public Guid UserId { get; set; }
    public Guid SpaceId { get; set; }
    public DateOnly BookingDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsFullDay { get; set; }
    public Guid VehicleId { get; set; }
    public Guid? SlotId { get; set; }
}

public class AdminCancelBookingRequestDto
{
    public string? Reason { get; set; }
    public bool FullRefund { get; set; }
}

public class AdminCancelBookingResultDto
{
    public Guid BookingId { get; set; }
    public string Status { get; set; } = "cancelled";
    public int RefundPercent { get; set; }
    public decimal RefundAmount { get; set; }
    public RefundStatus? RefundStatus { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class AdminBookableSpaceDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Timezone { get; set; } = "Asia/Kolkata";
    public decimal PricePerHour { get; set; }
    public decimal? PricePerDay { get; set; }
    public List<string> VehicleTypes { get; set; } = new();
}

public class AdminUserVehicleDto
{
    public Guid Id { get; set; }
    public string VehicleType { get; set; } = string.Empty;
    public string? BrandModel { get; set; }
    public string? RegistrationNumber { get; set; }
    public bool IsBooked { get; set; }
}

public class AdminSlotDto
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string VehicleType { get; set; } = string.Empty;
}

public class AdminPricePreviewDto
{
    public int DurationMinutes { get; set; }
    public decimal BasePrice { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal Gst { get; set; }
    public decimal HostCommission { get; set; }
    public decimal HostPayout { get; set; }
    public decimal TotalPayable { get; set; }
}