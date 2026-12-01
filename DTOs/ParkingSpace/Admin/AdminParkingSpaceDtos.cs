using ParkMitra_BE.Enums;

namespace ParkMitra_BE.DTOs.ParkingSpace.Admin;

public class AdminSpacesQueryDto
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? City { get; set; }
    public string SortBy { get; set; } = "createdAt";
    public string SortOrder { get; set; } = "desc";
    public int Page { get; set; } = 1;
}

public class AdminSpaceCountsDto
{
    public int All { get; set; }
    public int Pending { get; set; }
    public int Live { get; set; }
    public int Disabled { get; set; }
    public int Rejected { get; set; }
}

public class AdminSpaceListItemDto
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public AdminSpaceStatus Status { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public Guid HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string? HostMobile { get; set; }
    public decimal PricePerHour { get; set; }
    public decimal? PricePerDay { get; set; }
    public int CarSlots { get; set; }
    public int BikeSlots { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public List<string> Features { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int ReapplyCount { get; set; }
}

public class AdminSpacesPageDto : AdminPagedDto<AdminSpaceListItemDto>
{
    public AdminSpaceCountsDto Counts { get; set; } = new();
}

public class AdminChecklistStateDto
{
    public Guid ItemId { get; set; }
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public bool Mandatory { get; set; }
    public bool Active { get; set; }
    public string State { get; set; } = "pending";
    public string? Remark { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAt { get; set; }
}

public class AdminSpaceDetailDto : AdminSpaceListItemDto
{
    public string? Description { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public string Timezone { get; set; } = "Asia/Kolkata";
    public List<string> ImageUrls { get; set; } = new();
    public string? HostEmail { get; set; }
    public bool HostPhoneVerified { get; set; }
    public string? ReviewedByName { get; set; }
    public string? RejectionReason { get; set; }
    public string? DisabledReason { get; set; }
    public DateTime? DisabledAt { get; set; }
    public string? DisabledByName { get; set; }
    public int UpcomingBookingsCount { get; set; }
    public List<AdminChecklistStateDto> Checklist { get; set; } = new();
}

public class AdminVerificationEntryDto
{
    public Guid ItemId { get; set; }
    public string State { get; set; } = "pending";
    public string? Remark { get; set; }
}

public class AdminVerificationUpdateDto
{
    public List<AdminVerificationEntryDto> Items { get; set; } = new();
}

public class AdminSpaceReviewRequestDto
{
    public string Action { get; set; } = string.Empty; // approve / reject
    public string? Reason { get; set; }
}

public class AdminSpaceAvailabilityRequestDto
{
    public bool Available { get; set; }
    public string? Reason { get; set; }
}