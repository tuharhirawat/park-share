using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.ParkingSpace.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/verification-checklist")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations)]
    public class AdminVerificationChecklistController : ControllerBase
    {
        private readonly AdminVerificationChecklistService _service;

        public AdminVerificationChecklistController(AdminVerificationChecklistService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetChecklist()
            => Ok(await _service.GetChecklistAsync());

        [HttpPost("create")]
        public async Task<IActionResult> Create([FromBody] AdminChecklistCreateDto body)
        {
            var (error, message, item) = await _service.CreateChecklistItemAsync(body);
            return error == null ? Ok(item) : Fail(error, message!);
        }

        [HttpPatch("update/{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] AdminChecklistUpdateDto body)
        {
            var (error, message, item) = await _service.UpdateChecklistItemAsync(id, body);
            return error == null ? Ok(item) : Fail(error, message!);
        }

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };
            return error == "ITEM_NOT_FOUND" ? NotFound(body) : BadRequest(body);
        }
    }
}