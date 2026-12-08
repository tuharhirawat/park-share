using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Repositories;

public class LocationRepository
{
    private readonly ApplicationDbContext _context;

    public LocationRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<List<state>> GetActiveStatesAsync()
    {
        return _context.states
            .AsNoTracking()
            .Where(s => s.is_active)
            .OrderBy(s => s.name)
            .ToListAsync();
    }

    public Task<List<city>> GetActiveCitiesByStateIdAsync(Guid stateId)
    {
        return _context.cities
            .AsNoTracking()
            .Where(c => c.state_id == stateId
                        && c.is_active
                        && c.state.is_active)
            .OrderBy(c => c.name)
            .ToListAsync();
    }

    public Task<List<city>> GetActiveCitiesByStateNameAsync(string stateName)
    {
        return _context.cities
            .AsNoTracking()
            .Where(c => c.is_active
                        && c.state.is_active
                        && c.state.name.ToLower() == stateName)
            .OrderBy(c => c.name)
            .ToListAsync();
    }
}