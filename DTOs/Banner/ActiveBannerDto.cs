namespace ParkMitra_BE.DTOs.Banner;

public class ActiveBannerDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public string? ImageUrl { get; set; }
    public string? LinkUrl { get; set; }
    public string BannerType { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}