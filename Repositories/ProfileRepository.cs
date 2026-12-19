using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;

namespace ParkMitra_BE.Repositories
{
    public record ProfileBasic(Guid UserId, string? FullName, string? Mobile, string? Email);

    public class ProfileRepository
    {
        private readonly ApplicationDbContext _context;

        public ProfileRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Dictionary<Guid, ProfileBasic>> GetBasicsAsync(IEnumerable<Guid?> userIds)
        {
            var ids = userIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<Guid, ProfileBasic>();

            return await _context.profiles.AsNoTracking()
                .Where(p => ids.Contains(p.user_id))
                .Select(p => new ProfileBasic(p.user_id, p.full_name, p.mobile_number, p.email))
                .ToDictionaryAsync(p => p.UserId);
        }

        // True when the account exists and is not ACTIVE (blocked, or any other non-active status)
        public async Task<bool> IsBlockedAsync(Guid userId) =>
            await _context.profiles.AsNoTracking()
                .AnyAsync(p => p.user_id == userId && p.current_status.ToUpper() != "ACTIVE");
    }

    public static class ProfileLookupExtensions
    {
        public static string? NameOf(this Dictionary<Guid, ProfileBasic> people, Guid? userId) =>
            userId.HasValue && people.TryGetValue(userId.Value, out var person) ? person.FullName : null;
    }
}