using ParkMitra_BE.DTOs.Location;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services;

public class LocationService
{
    private readonly LocationRepository _locationRepository;

    public LocationService(LocationRepository locationRepository)
    {
        _locationRepository = locationRepository;
    }

    public async Task<List<StateDto>> GetActiveStatesAsync()
    {
        var states = await _locationRepository.GetActiveStatesAsync();

        return states.Select(s => new StateDto
        {
            id = s.id,
            name = s.name,
            code = s.code
        }).ToList();
    }

    public async Task<List<CityDto>> GetActiveCitiesByStateAsync(Guid stateId)
    {
        var cities = await _locationRepository.GetActiveCitiesByStateIdAsync(stateId);

        return cities.Select(c => new CityDto
        {
            id = c.id,
            name = c.name
        }).ToList();
    }
}