namespace ParkMitra_BE.Models;

public partial class host_payout_account
{
    public Guid user_id { get; set; }
    public string account_holder { get; set; } = null!;
    public string account_number_enc { get; set; } = null!;
    public string account_last4 { get; set; } = null!;
    public string ifsc { get; set; } = null!;
    public string? upi_id { get; set; }
    public string pan_enc { get; set; } = null!;
    public string pan_last4 { get; set; } = null!;
    public DateTime created_at { get; set; }
    public DateTime updated_at { get; set; }
}