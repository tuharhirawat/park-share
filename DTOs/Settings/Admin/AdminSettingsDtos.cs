namespace ParkMitra_BE.DTOs.Settings.Admin;

public class AdminPricingValuesDto
{
    public decimal HostCommissionPercent { get; set; }
    public bool ServiceFeeEnabled { get; set; }
    public decimal ServiceFeePercent { get; set; }
    public bool GstEnabled { get; set; }
    public decimal GstPercent { get; set; }
}

public class AdminPricingDto : AdminPricingValuesDto
{
    public string Version { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
}

public class AdminPricingUpdateDto : AdminPricingValuesDto
{
    public string? Reason { get; set; }
}

public class AdminPricingHistoryItemDto
{
    public long Id { get; set; }
    public string Version { get; set; } = string.Empty;
    public AdminPricingValuesDto Values { get; set; } = new();
    public AdminPricingValuesDto? Previous { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid? ChangedBy { get; set; }           
    public string? ChangedByName { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class AdminCompanyUpdateDto
{
    public string? LegalName { get; set; }
    public string? Cin { get; set; }
    public string? Gstin { get; set; }
    public string? Address { get; set; }
    public string? State { get; set; }
    public string? City { get; set; }
    public string? Pincode { get; set; }
    public string? SupportEmail { get; set; }
    public string? SupportPhone { get; set; }
    public string? Website { get; set; }
}

public class AdminCompanyDto : AdminCompanyUpdateDto
{
    public bool IsConfigured { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
}

public class AdminTeamMemberDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Mobile { get; set; }
    public string Role { get; set; } = string.Empty;      
    public string Status { get; set; } = string.Empty;  
    public DateTime? SinceAt { get; set; }
    public string? AddedByName { get; set; }
}

public class AdminTeamPageDto : AdminPagedDto<AdminTeamMemberDto>
{
    public List<string> AssignableRoles { get; set; } = new();
}

public class AdminTeamRoleRequestDto
{
    public string? Role { get; set; }
}

public class AdminProfileDto
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? MobileNumber { get; set; }
    public bool PhoneVerified { get; set; }
    public string Role { get; set; } = string.Empty;
}

public class AdminProfileUpdateDto
{
    public string? FullName { get; set; }
}

public class AdminChangePasswordDto
{
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
}
