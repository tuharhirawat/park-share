using ParkMitra_BE.Enums;

namespace ParkMitra_BE.Models;

public partial class host_settlement
{
    public Guid id { get; set; }
   
    public Guid host_id { get; set; }
    
    public PayoutStatus status { get; set; }
    
    public DateOnly through_date { get; set; }
    
    public int lines_count { get; set; }
    
    public decimal base_total { get; set; }
    
    public decimal commission_total { get; set; }
    
    public decimal payout_total { get; set; }
    
    public Guid created_by { get; set; }
    
    public DateTime created_at { get; set; }
    
    public Guid? paid_by { get; set; }
    
    public DateTime? paid_at { get; set; }
    
    public string? payment_method { get; set; }
    
    public string? reference { get; set; }
    
    public string? note { get; set; }

    public string? hold_reason { get; set; }

    public Guid? held_by { get; set; }
    
    public DateTime? held_at { get; set; }
    
    public Guid? released_by { get; set; }
    
    public DateTime? released_at { get; set; }
}
