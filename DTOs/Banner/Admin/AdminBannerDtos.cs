namespace ParkMitra_BE.DTOs.Banner.Admin;

public class AdminBannersQueryDto
{
    public string? Search { get; set; }
    public string? Status { get; set; }                 
    public string SortBy { get; set; } = "createdAt";    
    public string SortOrder { get; set; } = "desc";
    public int Page { get; set; } = 1;
}

public class AdminBannerCountsDto
{
    public int All { get; set; }
    public int Live { get; set; }
    public int Scheduled { get; set; }
    public int Hidden { get; set; }
    public int Expired { get; set; }
}

public class AdminBannerDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string BannerType { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public string? ImageUrl { get; set; }
    public string? LinkUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public Guid CreatedBy { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public string? UpdatedByName { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class AdminBannersPageDto : AdminPagedDto<AdminBannerDto>
{
    public AdminBannerCountsDto Counts { get; set; } = new();
}

public class AdminBannerWriteDto
{
    public string? Title { get; set; }
    public string? BannerType { get; set; }
    public string? AltText { get; set; }
    public string? ImageUrl { get; set; }
    public string? LinkUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? StartDate { get; set; }
    public DateTimeOffset? EndDate { get; set; }
}

public class AdminBannerStatusRequestDto
{
    public bool IsActive { get; set; }
}