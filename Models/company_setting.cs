namespace ParkMitra_BE.Models;

public partial class company_setting
{
    public int id { get; set; }
    public string legal_name { get; set; } = null!;
    public string cin { get; set; } = null!;
    public string gstin { get; set; } = null!;
    public string address { get; set; } = null!;
    public string state_name { get; set; } = null!;
    public string city_name { get; set; } = null!;
    public string pincode { get; set; } = null!;
    public string support_email { get; set; } = null!;
    public string support_phone { get; set; } = null!;
    public string? website { get; set; }
    public Guid updated_by { get; set; }
    public DateTime updated_at { get; set; }
}