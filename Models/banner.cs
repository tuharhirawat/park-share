namespace ParkMitra_BE.Models;

public partial class banner
{
    public Guid id { get; set; }
    public string title { get; set; } = null!;
    public string? alt_text { get; set; }
    public string? image_url { get; set; }
    public string? link_url { get; set; }
    public string banner_type { get; set; } = "offer";
    public int display_order { get; set; }
    public bool is_active { get; set; }
    public DateTime start_date { get; set; }
    public DateTime end_date { get; set; }
    public Guid created_by { get; set; }
    public DateTime created_at { get; set; }
    public Guid? updated_by { get; set; }
    public DateTime? updated_at { get; set; }
}