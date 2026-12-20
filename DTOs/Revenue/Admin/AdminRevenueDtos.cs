using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Enums;

namespace ParkMitra_BE.DTOs.Revenue.Admin;

public class AdminAmountCountDto
{
    public decimal Amount { get; set; }
    public int Count { get; set; }
}

public class AdminReadyToPayDto : AdminAmountCountDto
{
    public int Hosts { get; set; }
}

public class AdminRevenueTotalsDto
{
    public decimal Gbv { get; set; }
    public decimal PreviousMonthGbv { get; set; }
    public decimal? GbvGrowthPercent { get; set; }
    public decimal PlatformCommission { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal Gst { get; set; }
    public decimal Refunded { get; set; }
    public decimal HostPayouts { get; set; }
    public int BookingsCount { get; set; }
}

public class AdminRevenueDayDto
{
    public DateOnly Date { get; set; }
    public decimal Gbv { get; set; }
    public int Bookings { get; set; }
}

public class AdminPayoutPositionDto
{
    public DateOnly EligibleThroughDate { get; set; }
    public int SettlementDelayDays { get; set; }
    public AdminReadyToPayDto ReadyToPay { get; set; } = new();
    public AdminAmountCountDto PendingPayouts { get; set; } = new();
    public AdminAmountCountDto PaidInMonth { get; set; } = new();
    public AdminAmountCountDto NotYetEligible { get; set; } = new();
    public AdminAmountCountDto RefundsPending { get; set; } = new();
    public AdminAmountCountDto OnHoldPayouts { get; set; } = new();
}

public class AdminRevenueOverviewDto
{
    public string Month { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
    public AdminRevenueTotalsDto Totals { get; set; } = new();
    public List<AdminRevenueDayDto> Daily { get; set; } = new();
    public AdminPayoutPositionDto Position { get; set; } = new();
}

public class AdminStatementHostDto
{
    public Guid HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public int Bookings { get; set; }
    public decimal BaseTotal { get; set; }
    public decimal CommissionTotal { get; set; }
    public decimal PayoutTotal { get; set; }
}

public class AdminStatementDto
{
    public string Month { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
    public AdminCompanyDto Company { get; set; } = new();
    public AdminRevenueTotalsDto Totals { get; set; } = new();
    public List<AdminStatementHostDto> Hosts { get; set; } = new();
    public bool HostsTruncated { get; set; }
}

public class AdminHostBalancesQueryDto
{
    public string? Search { get; set; }
    public string SortBy { get; set; } = "payout"; 
    public string SortOrder { get; set; } = "desc";
    public int Page { get; set; } = 1;
}

public class AdminHostBalanceDto
{
    public Guid HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string? HostMobile { get; set; }
    public string? HostEmail { get; set; }
    public int Lines { get; set; }
    public bool HasPayoutAccount { get; set; }
    public decimal BaseTotal { get; set; }
    public decimal CommissionTotal { get; set; }
    public decimal PayoutTotal { get; set; }
    public DateOnly? OldestBookingDate { get; set; }
}

public class AdminHostBalancesPageDto : AdminPagedDto<AdminHostBalanceDto>
{
    public DateOnly EligibleThroughDate { get; set; }
    public int TotalHosts { get; set; }
    public int TotalLines { get; set; }
    public decimal TotalPayout { get; set; }
}

public class AdminPayoutsQueryDto
{
    public string? Search { get; set; }
    public string? Status { get; set; }                  
    public string SortBy { get; set; } = "createdAt";   
    public string SortOrder { get; set; } = "desc";
    public int Page { get; set; } = 1;
}

public class AdminPayoutCountsDto
{
    public int All { get; set; }
    public int Pending { get; set; }
    public int Paid { get; set; }
    public int OnHold { get; set; }
    public decimal PendingAmount { get; set; }
}

public class AdminPayoutListItemDto
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public PayoutStatus Status { get; set; }
    public Guid HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string? HostMobile { get; set; }
    public int LinesCount { get; set; }
    public decimal PayoutTotal { get; set; }
    public DateOnly ThroughDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
    public string? HoldReason { get; set; }
    public DateTime? HeldAt { get; set; }
}

public class AdminPayoutDetailDto : AdminPayoutListItemDto
{
    public string? HostEmail { get; set; }
    public decimal BaseTotal { get; set; }
    public decimal CommissionTotal { get; set; }
    public string? CreatedByName { get; set; }
    public string? PaidByName { get; set; }
    public string? Note { get; set; }
    public string? HeldByName { get; set; }
    public DateTime? ReleasedAt { get; set; }
    public string? ReleasedByName { get; set; }
    public bool HasPayoutAccount { get; set; }
    public DateTime? AccountUpdatedAt { get; set; }
}

public class AdminPayoutsPageDto : AdminPagedDto<AdminPayoutListItemDto>
{
    public AdminPayoutCountsDto Counts { get; set; } = new();
}

public class AdminPayoutItemDto
{
    public Guid PaymentId { get; set; }
    public Guid BookingId { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public DateOnly? BookingDate { get; set; }
    public string SpaceTitle { get; set; } = string.Empty;
    public string SpaceCity { get; set; } = string.Empty;
    public string? PaymentType { get; set; }                    
    public decimal BasePrice { get; set; }
    public decimal HostCommission { get; set; }
    public decimal HostPayout { get; set; }
}

public class AdminCreatePayoutRequestDto
{
    public Guid HostId { get; set; }
    public DateOnly? ThroughDate { get; set; }               
    public List<Guid>? ExcludedPaymentIds { get; set; }      
    public decimal ExpectedAmount { get; set; } 
}

public class AdminCreatePayoutResultDto
{
    public Guid PayoutId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public int Lines { get; set; }
    public decimal TotalPayout { get; set; }
    public DateOnly ThroughDate { get; set; }
}

public class AdminReadyLineDto
{
    public Guid PaymentId { get; set; }
    public Guid BookingId { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public DateOnly? BookingDate { get; set; }
    public string SpaceTitle { get; set; } = string.Empty;
    public string SpaceCity { get; set; } = string.Empty;
    public string? PaymentType { get; set; }
    public decimal BasePrice { get; set; }
    public decimal HostCommission { get; set; }
    public decimal HostPayout { get; set; }
}

public class AdminHostLinesPageDto : AdminPagedDto<AdminReadyLineDto>
{
    public Guid HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string? HostMobile { get; set; }
    public bool HasPayoutAccount { get; set; }
    public DateOnly EligibleThroughDate { get; set; }         
    public DateOnly ThroughDate { get; set; } 
    public int TotalLines { get; set; }
    public decimal TotalPayout { get; set; }
}

public class AdminMarkPaidRequestDto
{
    public string? PaymentMethod { get; set; }                  
    public string? PaymentReference { get; set; }                       
    public string? PaymentNote { get; set; }
}

public class AdminHoldPayoutRequestDto
{
    public string? Reason { get; set; }
}

public class AdminPayoutAccountDto
{
    public Guid HostId { get; set; }
    public string AccountHolder { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string Ifsc { get; set; } = string.Empty;
    public string? UpiId { get; set; }
    public string PanMasked { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public class AdminRefundsQueryDto
{
    public string? Search { get; set; }
    public string? Status { get; set; }                    
    public string SortBy { get; set; } = "requestedAt";
    public string SortOrder { get; set; } = "asc";
    public int Page { get; set; } = 1;
}

public class AdminRefundCountsDto
{
    public int All { get; set; }
    public int Pending { get; set; }
    public int Refunded { get; set; }
    public decimal PendingAmount { get; set; }
}

public class AdminRefundDto
{
    public Guid PaymentId { get; set; }
    public string Reference { get; set; } = string.Empty;         
    public RefundStatus Status { get; set; }          
    public Guid BookingId { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? CustomerMobile { get; set; }
    public string? CustomerEmail { get; set; }
    public string SpaceTitle { get; set; } = string.Empty;
    public int RefundPercent { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Amount { get; set; }                          
    public string? RazorpayPaymentId { get; set; }                 
    public bool CancelledByAdmin { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string? ProcessedByName { get; set; }
    public string? GatewayRefundId { get; set; }
    public string? Note { get; set; }
}

public class AdminRefundsPageDto : AdminPagedDto<AdminRefundDto>
{
    public AdminRefundCountsDto Counts { get; set; } = new();
}

public class AdminMarkRefundedRequestDto
{
    public string? Reference { get; set; }
    public string? Note { get; set; }
}