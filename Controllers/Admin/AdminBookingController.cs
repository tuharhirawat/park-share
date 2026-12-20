using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.DTOs.Booking.Admin;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Filters;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/bookings")]
    [AdminAuthorize(UserRoles.Admin, UserRoles.Operations)]
    public class AdminBookingController : ControllerBase
    {
        private readonly AdminBookingService _adminBookingService;

        public AdminBookingController(AdminBookingService adminBookingService)
        {
            _adminBookingService = adminBookingService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllBookings([FromQuery] AdminBookingsRequestDto query)
            => Ok(await _adminBookingService.GetAllBookingsAsync(query));

        [HttpGet("booking-cities")]
        public async Task<IActionResult> GetBookingCities()
            => Ok(new { cities = await _adminBookingService.GetBookingCitiesForUserAsync() });

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetBooking(Guid id)
        {
            var result = await _adminBookingService.GetBookingByIdAsync(id);
            return result == null ? Fail("BOOKING_NOT_FOUND", "Booking not found.") : Ok(result);
        }

        [HttpGet("{id:guid}/spots")]
        public async Task<IActionResult> GetUserSpots(Guid id, [FromQuery] int page = 1)
        {
            var result = await _adminBookingService.GetUserSpotsByIdAsync(id, page);
            return result == null ? Fail("USER_NOT_FOUND", "User not found.") : Ok(result);
        }

        [HttpGet("{id:guid}/bookings")]
        public async Task<IActionResult> GetUserBookings(Guid id, [FromQuery] int page = 1)
        {
            var result = await _adminBookingService.GetAllBookingsForUserByIdAsync(id, page);
            return result == null ? Fail("USER_NOT_FOUND", "User not found.") : Ok(result);
        }

        [HttpGet("available-spaces")]
        public async Task<IActionResult> GetAvailableSpaces([FromQuery] string? search, [FromQuery] int page = 1)
            => Ok(await _adminBookingService.GetAllAvailableSpacesForBookingAsync(search, page));

        [HttpGet("spaces/{spaceId:guid}/bookable-slots")]
        public async Task<IActionResult> GetAvailableBookableSlots(
            Guid spaceId, [FromQuery] DateOnly date, [FromQuery] TimeOnly startTime,
            [FromQuery] TimeOnly endTime, [FromQuery] VehicleType vehicleType)
        {
            var result = await _adminBookingService.GetAvailableBookableSlotsAsync(spaceId, date, startTime, endTime, vehicleType);
            return result == null ? Fail("SPACE_NOT_FOUND", "Parking space not found.") : Ok(result);
        }

        [HttpGet("users/{userId:guid}/vehicles")]
        public async Task<IActionResult> GetUserVehicles(
            Guid userId, [FromQuery] Guid? spaceId, [FromQuery] DateOnly? date,
            [FromQuery] TimeOnly? startTime, [FromQuery] TimeOnly? endTime)
        {
            var result = await _adminBookingService.GetUserVehiclesAsync(userId, spaceId, date, startTime, endTime);
            return result == null ? Fail("USER_NOT_FOUND", "User not found.") : Ok(result);
        }

        [HttpGet("price-preview")]
        public async Task<IActionResult> PreviewPrice(
            [FromQuery] Guid spaceId, [FromQuery] DateOnly date, [FromQuery] TimeOnly startTime,
            [FromQuery] TimeOnly endTime, [FromQuery] bool isFullDay = false)
        {
            var (error, message, result) = await _adminBookingService.PreviewPriceAsync(spaceId, date, startTime, endTime, isFullDay);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        [HttpPost]
        public async Task<IActionResult> CreateBooking([FromBody] AdminCreateBookingRequestDto body)
        {
            var (error, message, result) = await _adminBookingService.CreateBookingForUserAsync(body);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        [HttpPost("{id:guid}/cancel")]
        public async Task<IActionResult> CancelBooking(Guid id, [FromBody] AdminCancelBookingRequestDto body)
        {
            var admin = HttpContext.GetAdmin();
            var (error, message, result) = await _adminBookingService.CancelBookingAsync(admin.UserId, id, body.Reason, body.FullRefund);
            return error == null ? Ok(result) : Fail(error, message!);
        }

        private IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };

            return error switch
            {
                "USER_NOT_FOUND" or "BOOKING_NOT_FOUND" or "SPACE_NOT_FOUND" => NotFound(body),
                "VEHICLE_CONFLICT" or "SLOT_CONFLICT" or "BOOKING_NOT_CANCELLABLE" => Conflict(body),
                _ => BadRequest(body)
            };
        }
    }
}
