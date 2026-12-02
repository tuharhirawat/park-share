namespace ParkMitra_BE.DTOs.Review.Admin;

public class AdminSpaceReviewDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string ReviewerName { get; set; } = string.Empty;
    public Guid? BookingId { get; set; }
    public int Rating { get; set; }
    public string? ReviewText { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsEdited { get; set; }
}

public class AdminSpaceReviewSummaryDto
{
    public int ReviewCount { get; set; }
    public decimal? AverageRating { get; set; }   // null when there are no reviews
    public int FiveStar { get; set; }
    public int FourStar { get; set; }
    public int ThreeStar { get; set; }
    public int TwoStar { get; set; }
    public int OneStar { get; set; }
    public DateTime? LatestReviewAt { get; set; }
}

public class AdminSpaceReviewsPageDto : AdminPagedDto<AdminSpaceReviewDto>
{
    public AdminSpaceReviewSummaryDto Summary { get; set; } = new();
}
