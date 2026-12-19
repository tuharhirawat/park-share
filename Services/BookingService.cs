using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Booking;
using ParkMitra_BE.DTOs.Host;
using ParkMitra_BE.DTOs.Payment;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services
{
    public class BookingService
    {
        private sealed record MyBookingRow(booking Booking, ComputedBookingStatus Status);
        private sealed record RefundInfo(decimal Amount, RefundStatus Status);

        private readonly ApplicationDbContext _context;
        private readonly string _paymentGateway;
        private readonly PricingSettingsRepository _pricingSettings;
        private readonly BookingRepository _bookingRepository;

        public BookingService(
            ApplicationDbContext context,
            IConfiguration configuration,
            PricingSettingsRepository pricingSettings,
            BookingRepository bookingRepository)
        {
            _context = context;
            _paymentGateway = configuration["PaymentGateway:Name"]
                ?? throw new InvalidOperationException("PaymentGateway Name is not configured.");
            _pricingSettings = pricingSettings;
            _bookingRepository = bookingRepository;
        }

        public async Task<SpaceBookingAvailabilityDto> GetSpaceBookingAvailabilityAsync(
            Guid spaceId, DateOnly date, TimeOnly startTime, TimeOnly endTime, Guid? excludeBookingId = null)
        { 
           return await _bookingRepository.GetAvailableSpacesForBookingAsync(spaceId, date, startTime, endTime, excludeBookingId);
        }

        public async Task<CreateBookingResultDto> CreateBookingAsync(
            Guid userId,
            CreateBookingRequestDto dto,
            bool isCreatedByAdmin = false)
        {
            var space = await _context.parking_spaces
                .Include(s => s.city)
                .FirstOrDefaultAsync(s => s.id == dto.SpaceId);

            if (space == null || !space.available || space.listing_status != "approved")
            {
                return new CreateBookingResultDto
                {
                    Success = false,
                    Message = "This space is not available for booking."
                };
            }

            var vehicle = await _context.vehicles.FirstOrDefaultAsync(v => v.id == dto.VehicleId && v.user_id == userId);

            if (vehicle == null)
            {
                return new CreateBookingResultDto { Success = false, Message = "Selected vehicle not found." };
            }

            if (dto.EndTime <= dto.StartTime)
            {
                return new CreateBookingResultDto { Success = false, Message = "Invalid time range." };
            }

            var durationMinutes = (int)(dto.EndTime.ToTimeSpan() - dto.StartTime.ToTimeSpan()).TotalMinutes;

            var availability = await _bookingRepository.GetAvailableSpacesForBookingAsync(dto.SpaceId, dto.BookingDate, dto.StartTime, dto.EndTime);
            if (availability.BookedVehicleIds.Contains(dto.VehicleId))
            {
                return new CreateBookingResultDto { Success = false, ErrorCode = "VEHICLE_CONFLICT", Message = "This vehicle already has a booking in this time range." };
            }

            if (dto.SlotId.HasValue && availability.BookedSlotIds.Contains(dto.SlotId.Value))
            {
                return new CreateBookingResultDto { Success = false, ErrorCode = "SLOT_CONFLICT", Message = "This slot was just booked. Please choose another." };
            }

            var rates = await _pricingSettings.GetCurrentAsync() ?? throw new InvalidDataException("pricing is not configured. Please add the details ");
            var basePrice = PricingCalculator.CalculateBasePrice(space, dto.BookingDate, durationMinutes, dto.IsFullDay);
            var pricing = PricingCalculator.Calculate(rates, basePrice);

            var (newBooking, newPayment) = BookingMapper.MapCreateBooking(
                userId, space, dto, durationMinutes, pricing, _paymentGateway, isCreatedByAdmin);

            await _bookingRepository.AddBookingWithPaymentAsync(newBooking, newPayment);

            return new CreateBookingResultDto
            {
                Success = true,
                BookingId = newBooking.id,
                PaymentId = newPayment.id,
                TotalPayable = pricing.TotalPayable
            };
        }

        public async Task<PagedResultDto<MySpaceBookingsDto>> GetMyBookingsAsync(Guid userId, MyBookingsQueryDto q)
        {
            var page = Math.Max(1, q.Page);
            var pageSize = Math.Clamp(q.PageSize, 1, 50);

            var query = _context.bookings.AsNoTracking()
                .Where(b => b.user_id == userId &&
                            (b.status == BookingStatus.Confirmed || b.status == BookingStatus.Cancelled));

            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var term = q.Search.Trim();
                var like = $"%{term}%";
                var idPrefix = (term.StartsWith("BK-", StringComparison.OrdinalIgnoreCase) ? term[3..] : term).ToLowerInvariant() + "%";

                query = query.Where(b =>
                    EF.Functions.ILike(b.id.ToString(), idPrefix) ||
                    EF.Functions.ILike(b.space_title, like) ||
                    EF.Functions.ILike(b.space_address, like) ||
                    EF.Functions.ILike(b.space_city, like) ||
                    (b.vehicle != null && b.vehicle.registration_number != null && EF.Functions.ILike(b.vehicle.registration_number, like)) ||
                    (b.slot != null && EF.Functions.ILike(b.slot.label, like)));
            }

            if (q.VehicleType.HasValue) 
                query = query.Where(b => b.vehicle_type == q.VehicleType.Value);
            
            if (q.DateFrom.HasValue) 
                query = query.Where(b => b.booking_date >= q.DateFrom.Value);
            
            if (q.DateTo.HasValue) 
                query = query.Where(b => b.booking_date <= q.DateTo.Value);

            var bookings = await query.Include(b => b.space).Include(b => b.vehicle).ToListAsync();

            var refunds = (await _context.booking_refunds.AsNoTracking().Where(r => r.user_id == userId).ToListAsync())
                .GroupBy(r => r.booking_id)
                .ToDictionary(
                    g => g.Key,
                    g => new RefundInfo(g.Sum(r => r.amount),
                                        g.Any(r => r.status == RefundStatus.pending) ? RefundStatus.pending : RefundStatus.refunded));

            var rows = bookings.Select(b => new MyBookingRow(b, BookingStatusCalculator.Compute(b, b.space?.timezone))).ToList();

            IEnumerable<MyBookingRow> filtered = q.Tab == "active"
                ? rows.Where(r => r.Status is ComputedBookingStatus.Active or ComputedBookingStatus.Upcoming)
                : rows.Where(r => r.Status is ComputedBookingStatus.Completed or ComputedBookingStatus.Cancelled);

            if (q.Tab == "history")
            {
                if (q.HistoryFilter == "completed")
                    filtered = filtered.Where(r => r.Status == ComputedBookingStatus.Completed);
                else if (q.HistoryFilter == "cancelled")
                    filtered = filtered.Where(r => r.Status == ComputedBookingStatus.Cancelled);

                filtered = q.Refund switch
                {
                    "pending" => filtered.Where(r => refunds.TryGetValue(r.Booking.id, out var x) && x.Status == RefundStatus.pending),
                    "refunded" => filtered.Where(r => refunds.TryGetValue(r.Booking.id, out var x) && x.Status == RefundStatus.refunded),
                    "none" => filtered.Where(r => !refunds.ContainsKey(r.Booking.id)),
                    _ => filtered
                };
            }

            var desc = q.SortOrder == SortDirection.desc;
            var text = StringComparer.OrdinalIgnoreCase;

            var sorted = q.SortBy switch
            {
                "date" => Order(filtered, r => StartOf(r.Booking), desc),
                "amount" => Order(filtered, r => r.Booking.total_price, desc),
                "space" => Order(filtered, r => r.Booking.space_title, desc, text),
                "vehicle" => Order(filtered, r => r.Booking.vehicle?.registration_number ?? string.Empty, desc, text),
                "duration" => Order(filtered, r => r.Booking.duration_minutes, desc),
                _ => Order(filtered, r => r.Booking.created_at, desc)
            };

            var ordered = sorted.ThenBy(r => r.Booking.id).ToList();
            var totalCount = ordered.Count;
            var pageRows = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            if (pageRows.Count == 0)
                return new PagedResultDto<MySpaceBookingsDto>
                {
                    Items = new List<MySpaceBookingsDto>(),
                    TotalCount = totalCount,
                    Page = page,
                    PageSize = pageSize
                };

            var spaceIds = pageRows.Select(r => r.Booking.space_id).Distinct().ToList();

            var titleUpdates = await _context.parking_space_update_requests
                .Where(u =>
                    u.field == "title" && 
                    spaceIds.Contains(u.space_id) && 
                    (u.status == "APPROVED" || u.status == "PENDING"))
                .OrderByDescending(u => u.created_at)
                .ToListAsync();

            var latestTitleBySpace = titleUpdates
                .GroupBy(u => u.space_id)
                .ToDictionary(g => g.Key, g => g.First());

            var items = pageRows.Select(r =>
            {
                var b = r.Booking;
                var displayTitle = b.space_title;

                if (latestTitleBySpace.TryGetValue(b.space_id, out var update))
                {
                    displayTitle =
                        !string.IsNullOrEmpty(update.new_value) && !string.IsNullOrEmpty(update.old_value) && update.new_value != update.old_value
                            ? $"{update.new_value} (previously {update.old_value})"
                            : update.new_value ?? update.old_value ?? b.space_title;
                }

                var hasRefund = refunds.TryGetValue(b.id, out var refund);

                return new MySpaceBookingsDto
                {
                    Id = b.id,
                    SpaceId = b.space_id,
                    SpaceTitle = displayTitle,
                    SpaceAddress = b.space_address,
                    SpaceCity = b.space_city,
                    SpaceLat = b.space?.lat,
                    SpaceLng = b.space?.lng,
                    SpaceTimezone = b.space?.timezone ?? "Asia/Kolkata",
                    DurationMinutes = b.duration_minutes,
                    TotalPrice = b.total_price,
                    Status = b.status,
                    ComputedStatus = r.Status,
                    BookingDate = b.booking_date,
                    StartTime = b.start_time,
                    EndTime = b.end_time,
                    CreatedAt = b.created_at,
                    IsCreatedByAdmin = b.is_created_by_admin,
                    VehicleId = b.vehicle_id,
                    VehicleType = b.vehicle_type,
                    VehicleNumber = b.vehicle?.registration_number,
                    SlotId = b.slot_id,
                    HasUsedFreeExtension = b.has_used_free_extension,
                    FreeExtensionMinutesUsed = b.free_extension_minutes_used,
                    RefundAmount = hasRefund ? refund!.Amount : null,
                    RefundStatus = hasRefund ? refund!.Status : null
                };
            }).ToList();

            return new PagedResultDto<MySpaceBookingsDto>
            { 
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize 
            };
        }

        public async Task<MySpaceBookingsCountDto> GetMySpaceBookingsCountAsync(Guid userId)
        {
            var bookings = await _context.bookings.AsNoTracking()
                .Where(b => b.user_id == userId &&
                            (b.status == BookingStatus.Confirmed || b.status == BookingStatus.Cancelled))
                .Include(b => b.space)
                .ToListAsync();

            var statuses = bookings.Select(b => BookingStatusCalculator.Compute(b, b.space?.timezone)).ToList();

            return new MySpaceBookingsCountDto
            {
                Active = statuses.Count(s => s is ComputedBookingStatus.Active or ComputedBookingStatus.Upcoming),
                Completed = statuses.Count(s => s == ComputedBookingStatus.Completed),
                Cancelled = statuses.Count(s => s == ComputedBookingStatus.Cancelled)
            };
        }

        public async Task<RescheduleBookingResultDto> PreviewRescheduleAsync(Guid userId, RescheduleBookingRequestDto dto)
        {
            try
            {
                var result = await CalculateRescheduleAsync(userId, dto);

                return new RescheduleBookingResultDto
                {
                    Success = true,
                    PaymentRequired = result.Pricing.TotalPayable > 0,
                    ExtraMinutes = result.ExtraMinutes,
                    CurrentBookingPrice = result.CurrentBookingTotal,
                    ParkingExtensionCost = result.ParkingExtensionCost,
                    GraceApplied = result.GraceApplied,
                    GraceDiscount = result.GraceDiscount,
                    ServiceFee = result.Pricing.ServiceFee,
                    Gst = result.Pricing.Gst,
                    TotalPayable = result.Pricing.TotalPayable,
                    NewBookingTotal = result.NewBookingTotal,
                    CanUseFreeExtension = !result.Booking.has_used_free_extension,
                    NextHasUsedFreeExtension = result.Booking.has_used_free_extension,
                    Message = result.Pricing.TotalPayable == 0
                        ? "Booking can be rescheduled."
                        : "Payment required."
                };
            }
            catch (InvalidOperationException ex)
            {
                return new RescheduleBookingResultDto
                {
                    Success = false,
                    Message = ex.Message
                };
            }
        }

        public async Task<RescheduleBookingResultDto> ConfirmRescheduleAsync(Guid userId, RescheduleBookingRequestDto dto)
        {
            try
            {
                var result = await CalculateRescheduleAsync(userId, dto);
                var booking = result.Booking;

                if (result.Pricing.TotalPayable == 0)
                {
                    booking.booking_date = dto.BookingDate;
                    booking.start_time = dto.StartTime;
                    booking.end_time = dto.EndTime;
                    booking.duration_minutes = result.NewDurationMinutes;
                    booking.updated_at = DateTime.UtcNow;

                    if (result.GraceApplied)
                    {
                        booking.has_used_free_extension = true;
                        booking.free_extension_minutes_used = 10;
                    }

                    await _context.SaveChangesAsync();

                    return new RescheduleBookingResultDto
                    {
                        Success = true,
                        Message = "Booking rescheduled successfully.",
                        PaymentRequired = false,
                        ExtraMinutes = result.ExtraMinutes,
                        CurrentBookingPrice = result.CurrentBookingTotal,
                        NewBookingTotal = result.NewBookingTotal,
                    };
                }

                // Paid change — a completed payment must already exist for this exact amount
                var paidPayment = await _context.payments
                    .Where(p => p.booking_id == booking.id
                        && p.user_id == userId
                        && p.payment_type == "reschedule"
                        && p.status == PaymentStatus.Paid
                        && p.payment_stage != "applied"
                        && p.total_payable == result.Pricing.TotalPayable)
                    .OrderByDescending(p => p.verified_at)
                    .FirstOrDefaultAsync();

                if (paidPayment == null)
                {
                    await CreateOrUpdatePendingReschedulePaymentAsync(
                        userId,
                        booking,
                        result.Pricing);

                    var pendingPayment = await _context.payments
                        .FirstAsync(p =>
                            p.booking_id == booking.id &&
                            p.user_id == userId &&
                            p.payment_type == "reschedule" &&
                            p.status == PaymentStatus.Pending);

                    return new RescheduleBookingResultDto
                    {
                        Success = true,
                        PaymentRequired = true,
                        PaymentId = pendingPayment.id,
                        ExtraMinutes = result.ExtraMinutes,
                        CurrentBookingPrice = result.CurrentBookingTotal,
                        ParkingExtensionCost = result.ParkingExtensionCost,
                        GraceApplied = result.GraceApplied,
                        GraceDiscount = result.GraceDiscount,
                        ServiceFee = result.Pricing.ServiceFee,
                        Gst = result.Pricing.Gst,
                        TotalPayable = result.Pricing.TotalPayable,
                        NewBookingTotal = result.NewBookingTotal,
                        Message = "Payment required."
                    };
                }

                booking.booking_date = dto.BookingDate;
                booking.start_time = dto.StartTime;
                booking.end_time = dto.EndTime;
                booking.duration_minutes = result.NewDurationMinutes;
                booking.total_price = result.NewBookingTotal;
                booking.updated_at = DateTime.UtcNow;

                if (result.GraceApplied)
                {
                    booking.has_used_free_extension = true;
                    booking.free_extension_minutes_used = 10;
                }

                paidPayment.payment_stage = "applied"; // prevents replay of the same paid record

                await _context.SaveChangesAsync();

                return new RescheduleBookingResultDto
                {
                    Success = true,
                    Message = "Booking rescheduled successfully.",
                    PaymentRequired = false,
                    ExtraMinutes = result.ExtraMinutes,
                    CurrentBookingPrice = result.CurrentBookingTotal,
                    ParkingExtensionCost = result.ParkingExtensionCost,
                    GraceApplied = result.GraceApplied,
                    GraceDiscount = result.GraceDiscount,
                    ServiceFee = result.Pricing.ServiceFee,
                    Gst = result.Pricing.Gst,
                    TotalPayable = result.Pricing.TotalPayable,
                    NewBookingTotal = result.NewBookingTotal,
                };
            }
            catch (InvalidOperationException ex)
            {
                return new RescheduleBookingResultDto { Success = false, Message = ex.Message };
            }
        }

        public async Task<PagedResultDto<HostBookingDto>> GetSpaceBookingsBySpaceIdAsync(
            Guid userId,
            Guid spaceId,
            ComputedBookingStatus status,
            int page,
            int pageSize,
            string sort,
            DateOnly? fromDate,
            DateOnly? toDate)
        {
            var space = await _context.parking_spaces
                .FirstOrDefaultAsync(s => s.id == spaceId && s.user_id == userId);

            if (space == null)
            {
                return new PagedResultDto<HostBookingDto>
                {
                    Items = new List<HostBookingDto>(),
                    TotalCount = 0,
                    Page = page,
                    PageSize = pageSize
                };
            }

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);

            var query = _context.bookings
                .Where(b =>
                    b.space_id == spaceId &&
                    (b.status == BookingStatus.Confirmed ||
                     b.status == BookingStatus.Cancelled));

            if (fromDate.HasValue)
            {
                query = query.Where(b => b.booking_date >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(b => b.booking_date <= toDate.Value);
            }

            var candidates = await query.ToListAsync();

            var matching = candidates
                .Where(b => BookingStatusCalculator.Compute(b, space.timezone) == status)
                .ToList();

            matching = sort.Equals("oldest", StringComparison.OrdinalIgnoreCase)
                ? matching
                    .OrderBy(b => b.booking_date)
                    .ThenBy(b => b.start_time)
                    .ToList()
                : matching
                    .OrderByDescending(b => b.booking_date)
                    .ThenByDescending(b => b.start_time)
                    .ToList();

            var totalCount = matching.Count;

            var pageBookings = matching
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var slotIds = pageBookings
                .Where(b => b.slot_id.HasValue)
                .Select(b => b.slot_id!.Value)
                .Distinct()
                .ToList();

            var slotLabelById = await _context.parking_slots
                .Where(s => slotIds.Contains(s.id))
                .ToDictionaryAsync(s => s.id, s => s.label);

            return new PagedResultDto<HostBookingDto>
            {
                Items = pageBookings
                    .Select(b =>
                        HostMapper.MapBooking(
                            b,
                            slotLabelById,
                            space.timezone))
                    .ToList(),

                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<BookingStatusCountsDto> GetBookingsCountBySpaceIdAsync(
            Guid userId,
            Guid spaceId,
            DateOnly? fromDate,
            DateOnly? toDate)
        {
            var space = await _context.parking_spaces
                .FirstOrDefaultAsync(s => s.id == spaceId && s.user_id == userId);

            if (space == null)
                return new BookingStatusCountsDto();

            var query = _context.bookings
                .Where(b =>
                    b.space_id == spaceId &&
                    (b.status == BookingStatus.Confirmed ||
                     b.status == BookingStatus.Cancelled));

            if (fromDate.HasValue)
            {
                query = query.Where(b => b.booking_date >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(b => b.booking_date <= toDate.Value);
            }

            var candidates = await query.ToListAsync();

            var counts = new BookingStatusCountsDto();

            foreach (var booking in candidates)
            {
                var computedStatus = BookingStatusCalculator.Compute(booking, space.timezone);

                switch (computedStatus)
                {
                    case ComputedBookingStatus.Upcoming: counts.Upcoming++; break;
                    case ComputedBookingStatus.Active: counts.Active++; break;
                    case ComputedBookingStatus.Completed: counts.Completed++; break;
                    case ComputedBookingStatus.Cancelled: counts.Cancelled++; break;
                }
            }

            return counts;
        }

        public async Task<CancelPreviewDto?> GetCancelPreviewAsync(Guid userId, Guid bookingId)
        {
            var b = await _context.bookings.AsNoTracking().Include(x => x.space)
                .FirstOrDefaultAsync(x => x.id == bookingId && x.user_id == userId);
            if (b == null) return null;

            var paid = await _bookingRepository.GetPaidPaymentsForBookingAsync(b.id);
            var hours = RefundPolicy.HoursBeforeStart(b, b.space?.timezone);

            if (!IsCancellable(b))
                return new CancelPreviewDto
                {
                    CanCancel = false,
                    Message = b.status != BookingStatus.Confirmed
                        ? "Only confirmed bookings can be cancelled."
                        : "This booking has already started, so it can't be cancelled.",
                    AmountPaid = paid.Sum(p => p.total_payable ?? 0m)
                };

            var percent = RefundPolicy.Percent(hours);

            return new CancelPreviewDto
            {
                CanCancel = true,
                HoursBeforeStart = Math.Round(hours, 1),
                AmountPaid = paid.Sum(p => p.total_payable ?? 0m),
                RefundPercent = percent,
                RefundAmount = paid.Sum(p => RefundPolicy.RefundAmount(p.total_payable ?? 0m, percent))
            };
        }

        public async Task<CancelBookingResultDto> CancelAsync(Guid userId, Guid bookingId)
        {
            var b = await _context.bookings.Include(x => x.space)
                .FirstOrDefaultAsync(x => x.id == bookingId && x.user_id == userId);

            if (b == null)
                return new CancelBookingResultDto { Success = false, Message = "Booking not found." };

            if (!IsCancellable(b))
                return new CancelBookingResultDto
                {
                    Success = false,
                    ErrorCode = "BOOKING_NOT_CANCELLABLE",
                    Message = "This booking can no longer be cancelled."
                };

            var paid = await _bookingRepository.GetPaidPaymentsForBookingAsync(b.id);
            var percent = RefundPolicy.Percent(RefundPolicy.HoursBeforeStart(b, b.space?.timezone));

            decimal refund;
            try
            {
                refund = await _bookingRepository.CancelBookingAsync(b, paid, percent, userId, byAdmin: false, reason: null);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                return new CancelBookingResultDto
                {
                    Success = false,
                    ErrorCode = "BOOKING_NOT_CANCELLABLE",
                    Message = "This booking was already cancelled."
                };
            }

            return new CancelBookingResultDto
            {
                Success = true,
                RefundPercent = percent,
                RefundAmount = refund,
                Message = refund > 0
                    ? $"Booking cancelled. A refund of ₹{refund:0.##} will be sent to your original payment method."
                    : "Booking cancelled. This cancellation is not eligible for a refund."
            };
        }

        public async Task<PricePreviewDto?> GetPricePreviewAsync(Guid spaceId, DateOnly date, TimeOnly start, TimeOnly end, bool isFullDay)
        {
            var space = await _context.parking_spaces.AsNoTracking()
                .FirstOrDefaultAsync(s => s.id == spaceId && s.available && s.listing_status == "approved");
            if (space == null || end <= start)
                return null;

            var minutes = (int)(end.ToTimeSpan() - start.ToTimeSpan()).TotalMinutes;
            
            var pricing = PricingCalculator.Calculate(
                await _pricingSettings.GetCurrentAsync() ?? throw new InvalidDataException("pricing is not configured. Please add the details "),
                PricingCalculator.CalculateBasePrice(space, date, minutes, isFullDay)
            );

            return new PricePreviewDto
            {
                DurationMinutes = minutes,
                BasePrice = pricing.BasePrice,
                ServiceFee = pricing.ServiceFee,
                Gst = pricing.Gst,
                TotalPayable = pricing.TotalPayable
            };
        }

        // helpers

        private async Task<(
            booking Booking,
            int NewDurationMinutes,
            int ExtraMinutes,
            decimal ParkingExtensionCost,
            decimal GraceDiscount,
            bool GraceApplied,
            PricingResultDto Pricing,
            decimal CurrentBookingTotal,
            decimal NewBookingTotal
        )>
        CalculateRescheduleAsync(
            Guid userId,
            RescheduleBookingRequestDto dto)
        {
            var booking = await _context.bookings
                .Include(b => b.space)
                .FirstOrDefaultAsync(b =>
                    b.id == dto.BookingId &&
                    b.user_id == userId);

            if (booking == null)
                throw new InvalidOperationException("Booking not found.");

            if (booking.status == BookingStatus.Cancelled)
                throw new InvalidOperationException("This booking is already cancelled. Please refresh your page to view the latest data.");

            if (booking.status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Only confirmed bookings can be rescheduled.");

            if (dto.EndTime <= dto.StartTime)
                throw new InvalidOperationException("End time must be after start time.");

            var newDurationMinutes =
                (int)(dto.EndTime.ToTimeSpan() - dto.StartTime.ToTimeSpan()).TotalMinutes;

            if (newDurationMinutes <= 0)
                throw new InvalidOperationException("Invalid booking duration.");

            var tz = TimeZoneInfo.FindSystemTimeZoneById(booking.space.timezone ?? "Asia/Kolkata");

            var nowInSpaceTz = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);

            // Ignore seconds and milliseconds since users select only HH:mm
            nowInSpaceTz = new DateTime(
                nowInSpaceTz.Year,
                nowInSpaceTz.Month,
                nowInSpaceTz.Day,
                nowInSpaceTz.Hour,
                nowInSpaceTz.Minute,
                0);

            var originalBookingStart = booking.booking_date!.Value.ToDateTime(booking.start_time ?? TimeOnly.MinValue);
            var bookingAlreadyStarted = originalBookingStart <= nowInSpaceTz;

            if (bookingAlreadyStarted)
            {
                // Active booking: start is fixed and legitimately in the past.
                // Only the new END time needs to still be in the future.
                var newBookingEnd = dto.BookingDate.ToDateTime(dto.EndTime);

                if (newBookingEnd <= nowInSpaceTz)
                    throw new InvalidOperationException("New end time must be after the current time.");
            }
            else
            {
                // Not started yet: this is a genuine reschedule — new start must be future.
                var bookingStart = dto.BookingDate.ToDateTime(dto.StartTime);

                if (bookingStart < nowInSpaceTz)
                    throw new InvalidOperationException("Cannot reschedule to a past time.");
            }

            var availability = await _bookingRepository.GetAvailableSpacesForBookingAsync(
                booking.space_id, dto.BookingDate, dto.StartTime, dto.EndTime, booking.id);

            if (booking.vehicle_id.HasValue &&
                availability.BookedVehicleIds.Contains(booking.vehicle_id.Value))
            {
                throw new InvalidOperationException(
                    "This vehicle already has another booking during the selected time.");
            }

            if (booking.slot_id.HasValue &&
                availability.BookedSlotIds.Contains(booking.slot_id.Value))
            {
                throw new InvalidOperationException(
                    "This parking slot has already been booked.");
            }

            var extraMinutes =
                newDurationMinutes - booking.duration_minutes;

            decimal parkingExtensionCost = 0;

            if (extraMinutes > 0)
            {
                parkingExtensionCost =
                    Math.Round(
                        (extraMinutes / 60m) * booking.space.price_per_hour,
                        MidpointRounding.AwayFromZero);
            }

            decimal payableParkingExtensionCost = parkingExtensionCost;
            decimal graceDiscount = 0;
            bool graceApplied = false;

            if (dto.ApplyGraceExtension &&
                extraMinutes >= 30 &&
                parkingExtensionCost > 0 &&
                !booking.has_used_free_extension)
            {
                graceApplied = true;

                graceDiscount =
                    Math.Round(
                        (10m / 60m) * booking.space.price_per_hour,
                        MidpointRounding.AwayFromZero);

                payableParkingExtensionCost =
                    Math.Max(0, parkingExtensionCost - graceDiscount);
            }

            var pricing = PricingCalculator.Calculate(await _pricingSettings.GetCurrentAsync() ?? throw new InvalidDataException("pricing is not configured. Please add the details "), payableParkingExtensionCost);

            decimal currentBookingTotal = booking.total_price;

            decimal newBookingTotal = booking.total_price + pricing.TotalPayable;

            return (
                booking,
                newDurationMinutes,
                extraMinutes,
                parkingExtensionCost,
                graceDiscount,
                graceApplied,
                pricing,
                currentBookingTotal,
                newBookingTotal
            );
        }

        private async Task<Guid> CreateOrUpdatePendingReschedulePaymentAsync(
            Guid userId,
            booking booking,
            PricingResultDto pricing)
        {
            var existingPayment = await _context.payments
                .FirstOrDefaultAsync(p =>
                    p.booking_id == booking.id &&
                    p.payment_type == "reschedule" &&
                    p.status == PaymentStatus.Pending);

            if (existingPayment != null)
            {
                existingPayment.amount = pricing.TotalPayable;
                existingPayment.base_price = pricing.BasePrice;
                existingPayment.host_payout = pricing.HostPayout;
                existingPayment.host_commission = pricing.HostCommission;
                existingPayment.platform_fee = pricing.ServiceFee;
                existingPayment.gst_amount = pricing.Gst;
                existingPayment.total_payable = pricing.TotalPayable;
                existingPayment.pricing_version = pricing.Version;

                await _context.SaveChangesAsync();

                return existingPayment.id;
            }

            var paymentId = Guid.NewGuid();

            _context.payments.Add(new payment
            {
                id = paymentId,
                booking_id = booking.id,
                user_id = userId,
                amount = pricing.TotalPayable,
                currency = "INR",
                status = PaymentStatus.Pending,
                payment_type = "reschedule",
                base_price = pricing.BasePrice,
                host_payout = pricing.HostPayout,
                host_commission = pricing.HostCommission,
                platform_fee = pricing.ServiceFee,
                gst_amount = pricing.Gst,
                total_payable = pricing.TotalPayable,
                pricing_version = pricing.Version,
                payment_stage = "initiated",
                gateway_name = _paymentGateway,
                created_at = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return paymentId;
        }

        // Only a confirmed booking that has not started yet can be cancelled
        private static bool IsCancellable(booking b) =>
            b.status == BookingStatus.Confirmed &&
            BookingStatusCalculator.Compute(b, b.space?.timezone) == ComputedBookingStatus.Upcoming;

        private static IOrderedEnumerable<MyBookingRow> Order<TKey>(
            IEnumerable<MyBookingRow> rows, Func<MyBookingRow, TKey> key, bool desc, IComparer<TKey>? comparer = null) =>
            desc ? rows.OrderByDescending(key, comparer) : rows.OrderBy(key, comparer);

        private static DateTime StartOf(booking b) =>
            b.booking_date?.ToDateTime(b.start_time ?? TimeOnly.MinValue) ?? DateTime.MinValue;
    }
}