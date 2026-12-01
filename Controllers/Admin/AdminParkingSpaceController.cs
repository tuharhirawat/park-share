using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.ParkingSpace.Admin;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/parking-spaces")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations, UserRoles.FieldOfficer)]
    public class AdminParkingSpaceController : ControllerBase
    {
        private readonly AdminParkingSpaceService _service;

        public AdminParkingSpaceController(AdminParkingSpaceService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllSpaces([FromQuery] AdminSpacesQueryDto query)
            => Ok(await _service.GetAllSpacesAsync(query));

        [HttpGet("filtered-cities")]
        public async Task<IActionResult> GetFilteredCities()
            => Ok(new { cities = await _service.GetCitiesAssociatedToSpacesAsync() });

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetSpaceById(Guid id)
        {
            var space = await _service.GetSpaceDetailsByIdAsync(id);
            return space == null ? Fail("SPACE_NOT_FOUND", $"Parking space with '{id}' not found.") : Ok(space);
        }

        [HttpPut("{id:guid}/verification")]
        [AdminAuthorize(UserRoles.Admin, UserRoles.FieldOfficer)]
        public async Task<IActionResult> SaveVerification(Guid id, [FromBody] AdminVerificationUpdateDto body)
        {
            var (error, message, space) = await _service.SaveVerificationAsync(HttpContext.GetAdmin().UserId, id, body);
            return error == null ? Ok(space) : Fail(error, message!);
        }

        [HttpPost("{id:guid}/review")]
        [AdminAuthorize(UserRoles.Admin, UserRoles.FieldOfficer)]
        public async Task<IActionResult> Review(Guid id, [FromBody] AdminSpaceReviewRequestDto body)
        {
            var (error, message, space) = await _service.ReviewAsync(
                HttpContext.GetAdmin().UserId, id, body.Action, body.Reason);

            return error == null ? Ok(space) : Fail(error, message!);
        }

        [HttpPost("{id:guid}/availability")]
        public async Task<IActionResult> UpdateAvailability(Guid id, [FromBody] AdminSpaceAvailabilityRequestDto body)
        {
            var (error, message, space) = await _service.UpdateAvailabilityAsync(
                HttpContext.GetAdmin().UserId, id, body.Available, body.Reason);

            return error == null ? Ok(space) : Fail(error, message!);
        }

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };

            return error switch
            {
                "SPACE_NOT_FOUND" => NotFound(body),
                "SPACE_NOT_PENDING" or "SPACE_NOT_APPROVED" or "MANDATORY_ITEMS_PENDING" => Conflict(body),
                _ => BadRequest(body)
            };
        }
    }
}