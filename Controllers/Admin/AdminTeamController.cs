using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Admin;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/settings/team")]
    [AdminAuthorize(UserRoles.Admin)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AdminTeamController : ControllerBase
    {
        private readonly AdminTeamService _service;

        public AdminTeamController(AdminTeamService service) => _service = service;

        [HttpGet]
        public async Task<IActionResult> GetAdminTeam([FromQuery] int page = 1)
            => Ok(await _service.GetAdminTeamAsync(page));

        [HttpPut("{userId:guid}/role")]
        public async Task<IActionResult> AssignRole(Guid userId, [FromBody] AdminTeamRoleRequestDto body)
        {
            if (!IsSuperAdmin()) return Fail("FORBIDDEN_ROLE", "Only the Super Admin can manage the admin team.");

            var (error, message) = await _service.AssignRoleAsync(HttpContext.GetAdmin().UserId, userId, body.Role);
            return error == null ? Ok(new { success = true }) : Fail(error, message!);
        }

        [HttpDelete("{userId:guid}")]
        public async Task<IActionResult> RevokeRole(Guid userId)
        {
            if (!IsSuperAdmin()) return Fail("FORBIDDEN_ROLE", "Only the Super Admin can manage the admin team.");

            var (error, message) = await _service.RevokeRoleAsync(HttpContext.GetAdmin().UserId, userId);
            return error == null ? Ok(new { success = true }) : Fail(error, message!);
        }

        private bool IsSuperAdmin() =>
            HttpContext.GetAdmin().Role.Equals(UserRoles.SuperAdmin.ToString(), StringComparison.OrdinalIgnoreCase);

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };

            return error switch
            {
                "USER_NOT_FOUND" => NotFound(body),
                "FORBIDDEN_ROLE" or "SUPER_ADMIN_PROTECTED" or "CANNOT_CHANGE_OWN_ROLE" => StatusCode(StatusCodes.Status403Forbidden, body),
                "USER_BLOCKED" => Conflict(body),
                _ => BadRequest(body)
            };
        }
    }
}