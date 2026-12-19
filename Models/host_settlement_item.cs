namespace ParkMitra_BE.Models
{
    public partial class host_settlement_item
    {
        public Guid payment_id { get; set; }
        public Guid settlement_id { get; set; }
        public Guid booking_id { get; set; }
        public decimal base_price { get; set; }
        public decimal host_commission { get; set; }
        public decimal host_payout { get; set; }
    }
}
