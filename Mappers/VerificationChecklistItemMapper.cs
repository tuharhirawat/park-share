using ParkMitra_BE.DTOs.ParkingSpace.Admin;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Mappers
{
    public class VerificationChecklistItemMapper
    {
        public static AdminChecklistItemDto MapItem(verification_checklist_item i) => new()
        {
            Id = i.id,
            Label = i.label,
            Description = i.description,
            Category = i.category,
            Mandatory = i.is_mandatory,
            Active = i.is_active,
            Order = i.sort_order
        };
    }
}
