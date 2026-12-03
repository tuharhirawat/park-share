namespace ParkMitra_BE.DTOs.Dashboard.Admin;

public class AdminDashboardDto
{
    public string Month { get; set; } = string.Empty;         
    public DateTime GeneratedAt { get; set; }
    public AdminDashboardRevenueDto? Revenue { get; set; }           
    public AdminDashboardOperationsDto? Operations { get; set; }      
    public AdminDashboardVerificationDto? Verification { get; set; }    
}

public class AdminDashboardRevenueDto
{
    public decimal Gbv { get; set; }                 
    public decimal PreviousMonthGbv { get; set; }
    public decimal? GbvGrowthPercent { get; set; }   
    public decimal PlatformCommission { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal Gst { get; set; }
    public decimal HostPayouts { get; set; }
    public int BookingsCount { get; set; }
    public List<AdminDashboardCityDto> TopCities { get; set; } = new();
}

public class AdminDashboardCityDto
{
    public string City { get; set; } = string.Empty;
    public int Bookings { get; set; }
    public decimal Gbv { get; set; }
}

public class AdminDashboardOperationsDto
{
    public int ParkedNowCount { get; set; }
    public int LiveSpaces { get; set; }
    public int TotalBays { get; set; }
    public List<AdminDashboardParkedItemDto> ParkedNow { get; set; } = new();  
}

public class AdminDashboardParkedItemDto
{
    public Guid BookingId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string? VehicleNumber { get; set; }
    public string VehicleType { get; set; } = string.Empty;
    public string DriverName { get; set; } = string.Empty;
    public string SpaceTitle { get; set; } = string.Empty;
    public string SpaceCity { get; set; } = string.Empty;
    public string? SlotLabel { get; set; }
    public DateOnly? BookingDate { get; set; }  
    public TimeOnly? EndTime { get; set; }  
}

public class AdminDashboardVerificationDto
{
    public int PendingCount { get; set; }
    public List<AdminDashboardPendingSpaceDto> PendingSpaces { get; set; } = new();
}

public class AdminDashboardPendingSpaceDto
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string HostName { get; set; } = string.Empty;
    public int CarSlots { get; set; }
    public int BikeSlots { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime CreatedAt { get; set; }
}