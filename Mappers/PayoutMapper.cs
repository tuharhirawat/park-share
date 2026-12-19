namespace ParkMitra_BE.Mappers
{
    public static class PayoutMapper
    {
        public static string Reference(Guid id) => "PO-" + id.ToString("N")[..8].ToUpperInvariant();
        
        public static string BookingReference(Guid id) => "BK-" + id.ToString("N")[..8].ToUpperInvariant();
    }
}