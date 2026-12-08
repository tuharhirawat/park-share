using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Infrastructure.Clients;
using ParkMitra_BE.Mappers;

namespace ParkMitra_BE.Services;

public class AdminProfileService
{
    private readonly ApplicationDbContext _context;
    private readonly IAuthProviderClient _auth;

    public AdminProfileService(ApplicationDbContext context, IAuthProviderClient auth)
    {
        _context = context;
        _auth = auth;
    }

    public async Task<AdminProfileDto?> GetProfileAsync(Guid userId, string role)
    {
        var p = await _context.profiles.AsNoTracking().FirstOrDefaultAsync(x => x.user_id == userId);
        return p == null ? null : ProfileMapper.Map(p.user_id, p.full_name, p.email, p.mobile_number, p.is_phone_verified, role);
    }

    public async Task<(string? Error, string? Message, AdminProfileDto? Profile)> UpdateNameAsync(
        Guid userId, string role, string? fullName)
    {
        var name = fullName?.Trim() ?? string.Empty;
        if (name.Length < 2 || name.Length > 100 || name.Any(char.IsControl))
            return ("INVALID_INPUT", "Name must be 2 to 100 characters.", null);

        var p = await _context.profiles.FirstOrDefaultAsync(x => x.user_id == userId);
        if (p == null) return ("USER_NOT_FOUND", "Profile not found.", null);

        if (p.full_name != name)
        {
            p.full_name = name;
            p.updated_at = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        return (null, null, ProfileMapper.Map(p.user_id, p.full_name, p.email, p.mobile_number, p.is_phone_verified, role));
    }

    public async Task<(string? Error, string? Message)> ChangePasswordAsync(
        Guid userId, string accessToken, string? current, string? next)
    {
        if (string.IsNullOrEmpty(current))
            return ("INVALID_INPUT", "Enter your current password.");

        if (string.IsNullOrEmpty(next) || next.Length < 8 || next.Length > 72
            || !next.Any(char.IsLetter) || !next.Any(char.IsDigit))
            return ("INVALID_INPUT", "The new password must be 8 to 72 characters and include a letter and a number.");

        if (next == current)
            return ("INVALID_INPUT", "The new password must be different from the current one.");

        var email = await _context.profiles.AsNoTracking()
            .Where(x => x.user_id == userId).Select(x => x.email).FirstOrDefaultAsync();
        if (string.IsNullOrWhiteSpace(email)) return ("USER_NOT_FOUND", "Profile not found.");

        var check = await _auth.AuthenticatePasswordUserAsync(new { email = email.Trim().ToLowerInvariant(), password = current });
        if (!check.IsSuccessStatusCode)
            return ("INVALID_CURRENT_PASSWORD", "The current password is incorrect.");

        var update = await _auth.UpdateAuthenticatedUserAsync(accessToken, new { password = next });
        if (!update.IsSuccessStatusCode)
            return ("PASSWORD_UPDATE_FAILED", "The new password was not accepted. Try a different one.");

        return (null, null);
    }
}