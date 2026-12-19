using ParkMitra_BE.Enums;

namespace ParkMitra_BE.DTOs.Host;

public class HostPayoutAccountRequestDto
{
    public string? AccountHolder { get; set; }
    public string? AccountNumber { get; set; }
    public string? Ifsc { get; set; }
    public string? UpiId { get; set; }
    public string? Pan { get; set; }     
}

public class HostPayoutAccountDto
{
    public bool HasAccount { get; set; }
    public string? AccountHolder { get; set; }
    public string? AccountNumberMasked { get; set; }
    public string? Ifsc { get; set; }
    public string? UpiId { get; set; }
    public string? PanMasked { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class HostPayoutSummaryDto
{
    public bool HasPayoutAccount { get; set; }
    public decimal ReadyAmount { get; set; }        
    public decimal UpcomingAmount { get; set; }
    public decimal InPayoutAmount { get; set; }
    public decimal PaidTotal { get; set; }
    public DateTime? LastPaidAt { get; set; }
    public int SettlementDelayDays { get; set; }
    public string? SupportEmail { get; set; }
}

public class HostSettlementDto
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public PayoutStatus Status { get; set; }
    public int LinesCount { get; set; }
    public decimal BaseTotal { get; set; }
    public decimal CommissionTotal { get; set; }
    public decimal PayoutTotal { get; set; }
    public DateOnly ThroughDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
}

public class HostSettlementItemDto
{
    public string BookingReference { get; set; } = string.Empty;
    public DateOnly? BookingDate { get; set; }
    public string SpaceTitle { get; set; } = string.Empty;
    public string? PaymentType { get; set; }
    public decimal BasePrice { get; set; }
    public decimal HostCommission { get; set; }
    public decimal HostPayout { get; set; }
}