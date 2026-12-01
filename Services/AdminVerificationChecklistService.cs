using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.ParkingSpace.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using System.Linq.Expressions;

namespace ParkMitra_BE.Services;

public class AdminVerificationChecklistService
{
    private static readonly string[] Categories = { "Site inspection", "Documents" };

    private readonly ApplicationDbContext _context;

    public AdminVerificationChecklistService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<AdminChecklistItemDto>> GetChecklistAsync() =>
        await _context.verification_checklist_items.AsNoTracking()
            .OrderBy(i => i.sort_order).ThenBy(i => i.created_at)
            .Select(i => new AdminChecklistItemDto
            {
                Id = i.id,
                Label = i.label,
                Description = i.description,
                Category = i.category,
                Mandatory = i.is_mandatory,
                Active = i.is_active,
                Order = i.sort_order
            })
            .ToListAsync();

    public async Task<(string? Error, string? Message, AdminChecklistItemDto? Item)> CreateChecklistItemAsync(AdminChecklistCreateDto dto)
    {
        var label = dto.Label?.Trim();
        var description = dto.Description?.Trim();
        var category = Categories.FirstOrDefault(c => c.Equals(dto.Category?.Trim(), StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(label) || label.Length < 3 || label.Length > 200)
            return ("INVALID_INPUT", "Label must be between 3 and 200 characters.", null);
        if (category == null)
            return ("INVALID_INPUT", "Category must be 'Site inspection' or 'Documents'.", null);
        if (description is { Length: > 500 })
            return ("INVALID_INPUT", "Description must be 500 characters or fewer.", null);

        var lower = label.ToLower();
        if (await _context.verification_checklist_items.AnyAsync(i => i.label.ToLower() == lower))
            return ("INVALID_INPUT", "A checklist item with this label already exists.", null);

        var next = (await _context.verification_checklist_items.MaxAsync(i => (int?)i.sort_order) ?? 0) + 1;

        var item = new verification_checklist_item
        {
            id = Guid.NewGuid(),
            label = label,
            description = string.IsNullOrWhiteSpace(description) ? null : description,
            category = category,
            is_mandatory = dto.Mandatory,
            is_active = true,
            sort_order = next,
            created_at = DateTime.UtcNow
        };

        _context.verification_checklist_items.Add(item);
        await _context.SaveChangesAsync();
        return (null, null, VerificationChecklistItemMapper.MapItem(item));
    }

    public async Task<(string? Error, string? Message, AdminChecklistItemDto? Item)> UpdateChecklistItemAsync(Guid id, AdminChecklistUpdateDto dto)
    {
        var item = await _context.verification_checklist_items.FirstOrDefaultAsync(i => i.id == id);
        if (item == null) return ("ITEM_NOT_FOUND", "Checklist item not found.", null);

        if (dto.Description != null)
        {
            var d = dto.Description.Trim();
            if (d.Length > 500) return ("INVALID_INPUT", "Description must be 500 characters or fewer.", null);
            item.description = d.Length == 0 ? null : d;
        }
        if (dto.Mandatory.HasValue) item.is_mandatory = dto.Mandatory.Value;
        if (dto.Active.HasValue) item.is_active = dto.Active.Value;

        await _context.SaveChangesAsync();
        return (null, null, VerificationChecklistItemMapper.MapItem(item));
    }
}