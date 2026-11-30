using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/payments")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations)]
    public class AdminPaymentController : ControllerBase
    {
        private readonly AdminPaymentService _adminPaymentService;

        public AdminPaymentController(AdminPaymentService adminPaymentService)
        {
            _adminPaymentService = adminPaymentService;
        }

        [HttpPost("create-order")]
        public async Task<IActionResult> CreatePaymentOrder([FromBody] CreatePaymentOrderRequestDto body)
        {
            var result = await _adminPaymentService.CreateAdminPaymentOrderAsync(body.PaymentId);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("verify")]
        public async Task<IActionResult> VerifyPayment([FromBody] VerifyPaymentRequestDto body)
        {
            var result = await _adminPaymentService.VerifyAdminPaymentAsync(body);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("mark-failed")]
        public async Task<IActionResult> MarkPaymentFailed([FromBody] BookingIdRequestDto body)
        {
            await _adminPaymentService.MarkAdminPaymentFailedAsync(body.BookingId);
            return Ok(new { success = true });
        }

        [HttpPost("mark-abandoned")]
        public async Task<IActionResult> MarkPaymentAbandoned([FromBody] BookingIdRequestDto body)
        {
            await _adminPaymentService.MarkAdminPaymentAbandonedAsync(body.BookingId);
            return Ok(new { success = true });
        }
    }
}
