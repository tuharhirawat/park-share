using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/settings/profile")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations, UserRoles.FieldOfficer, UserRoles.Finance, UserRoles.Moderator, UserRoles.Support)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdminProfileController : ControllerBase
    {
        private readonly AdminProfileService _service;
        private readonly CookieService _cookieService;

        public AdminProfileController(AdminProfileService service, CookieService cookieService)
        {
            _service = service;
            _cookieService = cookieService;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var admin = HttpContext.GetAdmin();
            var profile = await _service.GetProfileAsync(admin.UserId, admin.Role);
            return profile == null ? Fail("USER_NOT_FOUND", "Profile not found.") : Ok(profile);
        }

        [HttpPut]
        public async Task<IActionResult> UpdateName([FromBody] AdminProfileUpdateDto body)
        {
            var admin = HttpContext.GetAdmin();
            var (error, message, profile) = await _service.UpdateNameAsync(admin.UserId, admin.Role, body.FullName);
            return error == null ? Ok(profile) : Fail(error, message!);
        }

        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] AdminChangePasswordDto body)
        {
            var token = _cookieService.GetAdminAccessToken(Request);
            if (string.IsNullOrEmpty(token)) return Unauthorized();

            var (error, message) = await _service.ChangePasswordAsync(HttpContext.GetAdmin().UserId, token, body.CurrentPassword, body.NewPassword);
            return error == null ? Ok(new { success = true }) : Fail(error, message!);
        }

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };
            return error == "USER_NOT_FOUND" ? NotFound(body) : BadRequest(body);
        }
    }
}