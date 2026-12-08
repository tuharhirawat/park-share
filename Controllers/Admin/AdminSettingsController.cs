using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/settings")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Finance)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdminSettingsController : ControllerBase
    {
        private readonly AdminSettingsService _service;

        public AdminSettingsController(AdminSettingsService service)
        {
            _service = service;
        }

        [HttpGet("pricing")]
        public async Task<IActionResult> GetPricing()
        {
            var pricing = await _service.GetPricingAsync();
            return pricing == null ? Fail("PRICING_NOT_CONFIGURED", "Pricing settings have not been set up.") : Ok(pricing);
        }

        [HttpPut("pricing")]
        public async Task<IActionResult> UpdatePricing([FromBody] AdminPricingUpdateDto body)
        {
            var (error, message, pricing) = await _service.UpdatePricingAsync(HttpContext.GetAdmin().UserId, body);
            return error == null ? Ok(pricing) : Fail(error, message!);
        }

        [HttpGet("pricing/history")]
        public async Task<IActionResult> GetPricingHistory([FromQuery] int page = 1) => 
            Ok(await _service.GetPricingHistoryAsync(page));

        [HttpGet("company")]
        public async Task<IActionResult> GetCompany() => 
            Ok(await _service.GetCompanyAsync());

        [HttpPut("company")]
        public async Task<IActionResult> UpdateCompany([FromBody] AdminCompanyUpdateDto body)
        {
            var (error, message, company) = await _service.UpdateCompanyAsync(HttpContext.GetAdmin().UserId, body);
            return error == null ? Ok(company) : Fail(error, message!);
        }

        [HttpGet("locations/states")]
        public async Task<IActionResult> GetStates() => 
            Ok(await _service.GetStatesAsync());

        [HttpGet("locations/cities")]
        public async Task<IActionResult> GetCities([FromQuery] string? state) => 
            Ok(await _service.GetCitiesAsync(state));

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };
            return error == "PRICING_NOT_CONFIGURED" ? Conflict(body) : BadRequest(body);
        }
    }
}