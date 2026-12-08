namespace ParkMitra_BE.Models;

public partial class pricing_setting
{
    public long id { get; set; }
    public decimal host_commission_percent { get; set; }
    public bool service_fee_enabled { get; set; }
    public decimal service_fee_percent { get; set; }
    public bool gst_enabled { get; set; }
    public decimal gst_percent { get; set; }
    public string reason { get; set; } = null!;
    public Guid? changed_by { get; set; }
    public DateTime changed_at { get; set; }
}
