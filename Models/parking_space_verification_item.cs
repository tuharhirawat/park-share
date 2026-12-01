namespace ParkMitra_BE.Models
{
    public class parking_space_verification_item
    {
        public Guid space_id { get; set; }
        public Guid item_id { get; set; }
        public string state { get; set; } = null!;
        public string? remark { get; set; }
        public Guid? verified_by { get; set; }
        public DateTime verified_at { get; set; }
    }
}
