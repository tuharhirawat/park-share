using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/refunds")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Finance)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdminRefundController : AdminApiController
    {
        private readonly AdminRefundService _service;

        public AdminRefundController(AdminRefundService service) => _service = service;

        [HttpGet]
        public async Task<IActionResult> GetRefunds([FromQuery] AdminRefundsQueryDto query)
            => Ok(await _service.GetRefundsAsync(query));

        [HttpPost("{paymentId:guid}/mark-refunded")]
        [AdminAuthorize(UserRoles.Finance)]
        public async Task<IActionResult> MarkRefunded(Guid paymentId, [FromBody] AdminMarkRefundedRequestDto body)
        {
            var (error, message, refund) = await _service.MarkRefundedAsync(HttpContext.GetAdmin().UserId, paymentId, body);
            return error == null ? Ok(refund) : Fail(error, message!);
        }
    }
}