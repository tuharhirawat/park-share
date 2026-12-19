using ParkMitra_BE.Enums;

namespace ParkMitra_BE.DTOs.Booking;

public class MyBookingsQueryDto
{
    public string Tab { get; set; } = "active";
    public string HistoryFilter { get; set; } = "all";
    public string Refund { get; set; } = "all";
    public string? Search { get; set; }
    public VehicleType? VehicleType { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public string SortBy { get; set; } = "created";
    public SortDirection SortOrder { get; set; } = SortDirection.desc;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}