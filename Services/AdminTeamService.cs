using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Services;

public class AdminTeamService
{
    private static readonly UserRoles[] Assignable =
    {
        UserRoles.Admin, UserRoles.Operations, UserRoles.FieldOfficer,
        UserRoles.Finance, UserRoles.Moderator, UserRoles.Support
    };

    private readonly ApplicationDbContext _context;

    public AdminTeamService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AdminTeamPageDto> GetAdminTeamAsync(int page)
    {
        page = AdminPaging.NormalizePage(page);

        var rows = await (
            from r in OnlyAdminRoles(_context.user_roles.AsNoTracking())
            join p in _context.profiles.AsNoTracking() on r.user_id equals p.user_id
            select new
            {
                r.user_id,
                r.role,
                r.created_at,
                r.assigned_by,
                p.full_name,
                p.email,
                p.mobile_number,
                p.current_status
            })
            .Take(1000)
            .ToListAsync();

        var members = rows
            .GroupBy(x => x.user_id)
            .Select(g => g.OrderBy(x => Array.IndexOf(AdminAuthorizationService.AdminRolePriority, x.role)).First())
            .OrderBy(x => x.role == UserRoles.SuperAdmin ? 0 : 1)
            .ThenBy(x => x.full_name)
            .ToList();

        var total = members.Count;
        var pageRows = members.Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize).ToList();

        var adderIds = pageRows.Where(x => x.assigned_by.HasValue).Select(x => x.assigned_by!.Value).Distinct().ToList();
        var names = adderIds.Count == 0
            ? new Dictionary<Guid, string?>()
            : await _context.profiles.AsNoTracking()
                .Where(p => adderIds.Contains(p.user_id))
                .ToDictionaryAsync(p => p.user_id, p => (string?)p.full_name);

        return new AdminTeamPageDto
        {
            Data = pageRows.Select(x => new AdminTeamMemberDto
            {
                UserId = x.user_id,
                Name = x.full_name ?? string.Empty,
                Email = x.email ?? string.Empty,
                Mobile = x.mobile_number,
                Role = x.role.ToString().ToLowerInvariant(),
                Status = string.Equals(x.current_status, "BLOCKED", StringComparison.OrdinalIgnoreCase) ? "blocked" : "active",
                SinceAt = x.created_at,
                AddedByName = x.assigned_by.HasValue ? names.GetValueOrDefault(x.assigned_by.Value) : null
            }).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total),
            AssignableRoles = Assignable.Select(r => r.ToString().ToLowerInvariant()).ToList()
        };
    }

    public async Task<(string? Error, string? Message)> AssignRoleAsync(Guid callerId, Guid userId, string? role)
    {
        var newRole = ParseAssignable(role);
        if (newRole == null)
            return ("INVALID_INPUT", "Role must be one of: admin, operations, fieldofficer, finance, moderator, support.");

        if (userId == callerId)
            return ("CANNOT_CHANGE_OWN_ROLE", "You cannot change your own role.");

        var profile = await _context.profiles.AsNoTracking().FirstOrDefaultAsync(p => p.user_id == userId);
        if (profile == null) return ("USER_NOT_FOUND", "User not found.");
        if (!string.Equals(profile.current_status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return ("USER_BLOCKED", "Blocked users cannot be given admin access.");

        var existing = await OnlyAdminRoles(_context.user_roles).Where(r => r.user_id == userId).ToListAsync();

        if (existing.Any(r => r.role == UserRoles.SuperAdmin))
            return ("SUPER_ADMIN_PROTECTED", "The Super Admin cannot be changed.");

        var keep = existing.FirstOrDefault(r => r.role == newRole);
        var remove = existing.Where(r => r != keep).ToList();

        if (keep == null)
            _context.user_roles.Add(new user_role
            {
                user_id = userId,
                role = newRole.Value,
                created_at = DateTime.UtcNow,
                assigned_by = callerId
            });

        if (remove.Count > 0) _context.user_roles.RemoveRange(remove);

        if (keep == null || remove.Count > 0)
            await _context.SaveChangesAsync(); 

        return (null, null);
    }

    public async Task<(string? Error, string? Message)> RevokeRoleAsync(Guid callerId, Guid userId)
    {
        if (userId == callerId)
            return ("CANNOT_CHANGE_OWN_ROLE", "You cannot remove your own admin access.");

        var existing = await OnlyAdminRoles(_context.user_roles).Where(r => r.user_id == userId).ToListAsync();

        if (existing.Count == 0) return (null, null);

        if (existing.Any(r => r.role == UserRoles.SuperAdmin))
            return ("SUPER_ADMIN_PROTECTED", "The Super Admin cannot be removed.");

        _context.user_roles.RemoveRange(existing);
        await _context.SaveChangesAsync();
        return (null, null);
    }

    private static IQueryable<user_role> OnlyAdminRoles(IQueryable<user_role> q) =>
        q.Where(r => r.role == UserRoles.SuperAdmin || r.role == UserRoles.Admin || r.role == UserRoles.Operations
                  || r.role == UserRoles.FieldOfficer || r.role == UserRoles.Finance
                  || r.role == UserRoles.Moderator || r.role == UserRoles.Support);

    private static UserRoles? ParseAssignable(string? role)
    {
        foreach (var r in Assignable)
            if (r.ToString().Equals(role?.Trim(), StringComparison.OrdinalIgnoreCase)) return r;
        return null;
    }
}