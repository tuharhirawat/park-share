using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/payouts")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Finance)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdminPayoutController : AdminApiController
    {
        private readonly AdminPayoutService _service;

        public AdminPayoutController(AdminPayoutService service) => _service = service;

        [HttpGet("host-balances")]
        public async Task<IActionResult> GetHostBalances([FromQuery] AdminHostBalancesQueryDto query)
            => Ok(await _service.GetHostBalancesAsync(query));

        [HttpGet]
        public async Task<IActionResult> GetPayouts([FromQuery] AdminPayoutsQueryDto query)
            => Ok(await _service.GetPayoutsAsync(query));

        [HttpGet("export")]
        public async Task<IActionResult> ExportPendingSheet()
        {
            var (error, message, bytes, fileName) = await _service.ExportPendingSheetAsync();
            return error == null ? File(bytes!, "text/csv; charset=utf-8", fileName) : Fail(error, message!);
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetPayout(Guid id)
        {
            var payout = await _service.GetPayoutAsync(id);
            return payout == null ? Fail("PAYOUT_NOT_FOUND", "Payout not found.") : Ok(payout);
        }

        [HttpGet("{id:guid}/items")]
        public async Task<IActionResult> GetPayoutItems(Guid id, [FromQuery] int page = 1)
        {
            var items = await _service.GetPayoutItemsAsync(id, page);
            return items == null ? Fail("PAYOUT_NOT_FOUND", "Payout not found.") : Ok(items);
        }

        [HttpGet("host-balances/{hostId:guid}/lines")]
        public async Task<IActionResult> GetHostLines(Guid hostId, [FromQuery] DateOnly? throughDate, [FromQuery] int page = 1)
        {
            var (error, message, result) = await _service.GetHostLinesAsync(hostId, throughDate, page);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        [HttpPost("create")]
        [AdminAuthorize(UserRoles.Finance)]
        public async Task<IActionResult> Create([FromBody] AdminCreatePayoutRequestDto body)
        {
            var (error, message, result) = await _service.CreatePayoutAsync(HttpContext.GetAdmin().UserId, body);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        [HttpPost("{id:guid}/mark-paid")]
        [AdminAuthorize(UserRoles.Finance)]
        public async Task<IActionResult> MarkPaid(Guid id, [FromBody] AdminMarkPaidRequestDto body)
        {
            var (error, message, payout) = await _service.MarkPaidAsync(HttpContext.GetAdmin().UserId, id, body);
            return error == null ? Ok(payout) : Fail(error, message!);
        }

        [HttpPost("{id:guid}/hold")]
        [AdminAuthorize(UserRoles.Finance)]
        public async Task<IActionResult> Hold(Guid id, [FromBody] AdminHoldPayoutRequestDto body)
        {
            var (error, message, payout) = await _service.HoldAsync(HttpContext.GetAdmin().UserId, id, body.Reason);
            return error == null ? Ok(payout) : Fail(error, message!);
        }

        [HttpPost("{id:guid}/release")]
        [AdminAuthorize(UserRoles.Finance)]
        public async Task<IActionResult> Release(Guid id)
        {
            var (error, message, payout) = await _service.ReleaseAsync(HttpContext.GetAdmin().UserId, id);
            return error == null ? Ok(payout) : Fail(error, message!);
        }

        [HttpGet("{id:guid}/account")]
        [AdminAuthorize(UserRoles.Finance)]
        public async Task<IActionResult> GetAccount(Guid id)
        {
            var (error, message, account) = await _service.GetPayoutAccountAsync(HttpContext.GetAdmin().UserId, id);
            return error == null ? Ok(account) : Fail(error, message!);
        }
    }
}