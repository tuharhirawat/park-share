namespace ParkMitra_BE.Models;

public partial class host_payout_account_view
{
    public long id { get; set; }
    public Guid host_id { get; set; }
    public Guid viewed_by { get; set; }
    public Guid? settlement_id { get; set; }
    public DateTime viewed_at { get; set; }
}