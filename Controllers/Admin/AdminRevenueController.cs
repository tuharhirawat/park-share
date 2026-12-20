// Controllers/Admin/AdminRevenueController.cs
using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Revenue.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/revenue")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Finance)]   // superadmin is always allowed
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdminRevenueController : AdminApiController
    {
        private readonly AdminRevenueService _service;

        public AdminRevenueController(AdminRevenueService service) => _service = service;

        [HttpGet("overview")]
        public async Task<IActionResult> GetOverview([FromQuery] string? month)
        {
            var (error, message, result) = await _service.GetOverviewAsync(month);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        [HttpGet("statement")]
        public async Task<IActionResult> GetStatement([FromQuery] string? month)
        {
            var (error, message, result) = await _service.GetStatementAsync(month);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        [HttpGet("export")]
        public async Task<IActionResult> Export([FromQuery] string? month)
        {
            var (error, message, bytes, fileName) = await _service.ExportMonthAsync(month);
            return error == null ? File(bytes!, "text/csv; charset=utf-8", fileName) : Fail(error, message!);
        }

        //private IActionResult Fail(string error, string message)
        //    => BadRequest(new { success = false, error, message });
    }
}