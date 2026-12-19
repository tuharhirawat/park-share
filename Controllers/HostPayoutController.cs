using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Host;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class HostPayoutController : ControllerBase
    {
        private readonly HostPayoutService _service;
        private readonly CurrentUserService _currentUserService;

        public HostPayoutController(HostPayoutService service, CurrentUserService currentUserService)
        {
            _service = service;
            _currentUserService = currentUserService;
        }

        private async Task<Guid?> GetUserIdAsync()
        {
            var accessToken = Request.Cookies["access_token"];
            if (string.IsNullOrEmpty(accessToken)) return null;
            var user = await _currentUserService.GetCurrentUserAsync(accessToken);
            return user?.UserId;
        }

        [HttpGet("Account/Details")]
        public async Task<IActionResult> GetUserAccountDetails()
        {
            var userId = await GetUserIdAsync();
            if (userId == null) return Unauthorized();

            return Ok(await _service.GetUserAccountDetailsAsync(userId.Value));
        }

        [HttpPut("Account")]
        public async Task<IActionResult> SaveAccount([FromBody] HostPayoutAccountRequestDto body)
        {
            var userId = await GetUserIdAsync();
            if (userId == null) return Unauthorized();

            var (error, message, account) = await _service.SaveAccountAsync(userId.Value, body);
            return error == null ? Ok(account) : BadRequest(new { success = false, error, message });
        }

        [HttpGet("Summary")]
        public async Task<IActionResult> GetSummary()
        {
            var userId = await GetUserIdAsync();
            if (userId == null) return Unauthorized();
            return Ok(await _service.GetSummaryAsync(userId.Value));
        }

        [HttpGet("Settlements")]
        public async Task<IActionResult> GetSettlements([FromQuery] int page = 1)
        {
            var userId = await GetUserIdAsync();
            if (userId == null) return Unauthorized();
            return Ok(await _service.GetSettlementsAsync(userId.Value, page));
        }

        [HttpGet("Settlements/{id:guid}/Items")]
        public async Task<IActionResult> GetSettlementItems(Guid id, [FromQuery] int page = 1)
        {
            var userId = await GetUserIdAsync();
            if (userId == null) return Unauthorized();

            var items = await _service.GetSettlementItemsAsync(userId.Value, id, page);
            return items == null ? NotFound() : Ok(items);
        }
    }
}