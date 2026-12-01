namespace ParkMitra_BE.Models
{
    public class verification_checklist_item
    {
        public Guid id { get; set; }
        public string label { get; set; } = null!;
        public string? description { get; set; }
        public string category { get; set; } = null!;
        public bool is_mandatory { get; set; }
        public bool is_active { get; set; }
        public int sort_order { get; set; }
        public DateTime created_at { get; set; }
    }
}
