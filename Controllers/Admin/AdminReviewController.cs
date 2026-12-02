using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/reviews")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations, UserRoles.FieldOfficer)]
    public class AdminReviewController : ControllerBase
    {
        private readonly AdminReviewService _adminReviewService;
        public AdminReviewController(AdminReviewService adminReviewService) 
        {
            _adminReviewService = adminReviewService;
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetSpaceReviews(Guid id, [FromQuery] int page = 1)
        {
            var result = await _adminReviewService.GetSpaceReviewsBySpaceIdAsync(id, page);
            return result == null ? Fail("SPACE_NOT_FOUND", $"Parking space with '{id}' not found.") : Ok(result);
        }

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };

            return error switch
            {
                "SPACE_NOT_FOUND" => NotFound(body),
                _ => BadRequest(body)
            };
        }
    }
}
