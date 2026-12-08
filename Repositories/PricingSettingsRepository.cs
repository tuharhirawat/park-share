using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Repositories
{
    public class PricingSettingsRepository
    {
        private readonly ApplicationDbContext _context;

        public PricingSettingsRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task<pricing_setting?> GetCurrentAsync() =>
            _context.pricing_settings.AsNoTracking().OrderByDescending(p => p.id).FirstOrDefaultAsync();

        public Task<int> CountAsync() => _context.pricing_settings.CountAsync();

        public Task<List<pricing_setting>> GetHistoryAsync(int skip, int take) =>
            _context.pricing_settings.AsNoTracking().OrderByDescending(p => p.id).Skip(skip).Take(take).ToListAsync();

        public async Task AddAsync(pricing_setting row)
        {
            _context.pricing_settings.Add(row);
            await _context.SaveChangesAsync();
        }
    }
}