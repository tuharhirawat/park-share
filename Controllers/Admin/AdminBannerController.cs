using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Banner.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/banners")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations)]
    public class AdminBannerController : ControllerBase
    {
        private readonly AdminBannerService _service;

        public AdminBannerController(AdminBannerService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetBanners([FromQuery] AdminBannersQueryDto query)
            => Ok(await _service.GetAllBannersAsync(query));

        [HttpPost("create")]
        public async Task<IActionResult> Create([FromBody] AdminBannerWriteDto body)
        {
            var (error, message, banner) = await _service.CreateAsync(HttpContext.GetAdmin().UserId, body);
            return error == null ? Ok(banner) : Fail(error, message!);
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Edit(Guid id, [FromBody] AdminBannerWriteDto body)
        {
            var (error, message, banner) = await _service.EditAsync(HttpContext.GetAdmin().UserId, id, body);
            return error == null ? Ok(banner) : Fail(error, message!);
        }

        [HttpPatch("{id:guid}/status")]
        public async Task<IActionResult> SetStatus(Guid id, [FromBody] AdminBannerStatusRequestDto body)
        {
            var (error, message, banner) = await _service.SetStatusAsync(HttpContext.GetAdmin().UserId, id, body.IsActive);
            return error == null ? Ok(banner) : Fail(error, message!);
        }

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };

            return error switch
            {
                "BANNER_NOT_FOUND" => NotFound(body),
                "BANNER_EXPIRED" => Conflict(body),
                _ => BadRequest(body)
            };
        }
    }
}