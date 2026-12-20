using Microsoft.AspNetCore.Mvc;

namespace ParkMitra_BE.Controllers.Admin
{
    // Every admin controller inherits this. It is the ONE place that turns an error code into an HTTP status.
    public abstract class AdminApiController : ControllerBase
    {
        private static readonly HashSet<string> NotFoundCodes = new()
        {
            "USER_NOT_FOUND", "BOOKING_NOT_FOUND", "SPACE_NOT_FOUND", "BANNER_NOT_FOUND", "ITEM_NOT_FOUND", "PAYOUT_NOT_FOUND",
            "REFUND_NOT_FOUND"
        };

        private static readonly HashSet<string> ForbiddenCodes = new()
        {
            "FORBIDDEN_ROLE", "SUPER_ADMIN_PROTECTED", "CANNOT_BLOCK_SELF", "CANNOT_CHANGE_OWN_ROLE"
        };

        private static readonly HashSet<string> ConflictCodes = new()
        {
            "VEHICLE_CONFLICT", "SLOT_CONFLICT", "BOOKING_NOT_CANCELLABLE", "BANNER_EXPIRED",
            "SPACE_NOT_PENDING", "SPACE_NOT_APPROVED", "MANDATORY_ITEMS_PENDING", "USER_BLOCKED", "PRICING_NOT_CONFIGURED",
            "NO_ELIGIBLE_LINES", "NO_PAYOUT_ACCOUNT", "PAYOUT_CONFLICT", "PAYOUT_CHANGED", "PAYOUT_NOT_PENDING",
            "PAYOUT_ON_HOLD", "PAYOUT_NOT_ON_HOLD", "DUPLICATE_REFERENCE", "REFUND_NOT_PENDING"
        };

        protected IActionResult Fail(string error, string message)
        {
            var body = new { success = false, error, message };

            if (NotFoundCodes.Contains(error)) return NotFound(body);
            if (ForbiddenCodes.Contains(error)) return StatusCode(StatusCodes.Status403Forbidden, body);
            if (ConflictCodes.Contains(error)) return Conflict(body);
            return BadRequest(body);
        }
    }
}