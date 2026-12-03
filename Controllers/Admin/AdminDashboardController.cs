using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/dashboard")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations, UserRoles.FieldOfficer, UserRoles.Finance, UserRoles.Moderator, UserRoles.Support)]
    public class AdminDashboardController : ControllerBase
    {
        private readonly AdminDashboardService _service;

        public AdminDashboardController(AdminDashboardService service)
        {
            _service = service;
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Get([FromQuery] string? month)
        {
            var admin = HttpContext.GetAdmin();
            var (error, message, dashboard) = await _service.GetDashboardAsync(admin.Role, month);

            return error == null
                ? Ok(dashboard)
                : BadRequest(new { success = false, error, message });
        }
    }
}