using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Booking.Admin;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Booking;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Repositories;

namespace ParkMitra_BE.Services
{
    public class AdminBookingService
    {
        private readonly ApplicationDbContext _context;
        private readonly PricingSettingsRepository _pricingSettings;
        private readonly BookingRepository _bookingRepository;
        private readonly string _paymentGateway;

        public AdminBookingService(
            ApplicationDbContext context,
            PricingSettingsRepository pricingSettings,
            BookingRepository bookingRepository,
            IConfiguration configuration)
        {
            _context = context;
            _pricingSettings = pricingSettings;
            _bookingRepository = bookingRepository;
            _paymentGateway = configuration["PaymentGateway:Name"]
                ?? throw new InvalidOperationException("PaymentGateway Name is not configured.");
        }

        private const int MinDurationMinutes = 30;

        private sealed record BookingRow(booking B, ComputedBookingStatus Status);

        public async Task<AdminPagedDto<AdminUserBookingDto>?> GetAllBookingsForUserByIdAsync(Guid userId, int page)
        {
            if (!await _context.profiles.AnyAsync(p => p.user_id == userId)) return null;

            page = AdminPaging.NormalizePage(page);

            var query = _context.bookings.AsNoTracking()
                .Where(b => b.user_id == userId &&
                            (b.status == BookingStatus.Confirmed || b.status == BookingStatus.Cancelled));

            var total = await query.CountAsync();

            var items = await query
                .Include(b => b.space)
                .Include(b => b.vehicle)
                .OrderByDescending(b => b.created_at)
                .ThenBy(b => b.id)
                .Skip(AdminPaging.Skip(page))
                .Take(AdminPaging.PageSize)
                .ToListAsync();

            var refundedIds = await GetFullyRefundedBookingIdsAsync(userId);

            return new AdminPagedDto<AdminUserBookingDto>
            {
                Data = items.Select(b => new AdminUserBookingDto
                {
                    Id = b.id,
                    SpotId = b.space_id,
                    SpotTitle = b.space_title,
                    VehicleNumber = b.vehicle?.registration_number,
                    BookingDate = b.booking_date,
                    StartTime = b.start_time,
                    EndTime = b.end_time,
                    TotalAmount = b.total_price,
                    Status = BookingMapper.ToAdminStatus(b, refundedIds.Contains(b.id))
                }).ToList(),
                Page = page,
                Limit = AdminPaging.PageSize,
                Total = total,
                TotalPages = AdminPaging.TotalPages(total)
            };
        }

        public async Task<AdminPagedDto<AdminUserSpotDto>?> GetUserSpotsByIdAsync(Guid userId, int page)
        {
            if (!await _context.profiles.AnyAsync(p => p.user_id == userId)) return null;

            page = AdminPaging.NormalizePage(page);

            var query = _context.parking_spaces.AsNoTracking().Where(s => s.user_id == userId);
            var total = await query.CountAsync();

            var items = await query
                .OrderByDescending(s => s.created_at)
                .ThenBy(s => s.id)
                .Skip(AdminPaging.Skip(page))
                .Take(AdminPaging.PageSize)
                .Select(s => new AdminUserSpotDto
                {
                    Id = s.id,
                    Title = s.title,
                    Address = s.address,
                    City = s.city.name,
                    PricePerHour = s.price_per_hour,
                    VerificationStatus = s.listing_status,
                    IsLive = s.available && s.listing_status == "approved",
                    CreatedAt = s.created_at
                })
                .ToListAsync();

            return new AdminPagedDto<AdminUserSpotDto>
            {
                Data = items,
                Page = page,
                Limit = AdminPaging.PageSize,
                Total = total,
                TotalPages = AdminPaging.TotalPages(total)
            };
        }

        public async Task<AdminBookingsPageDto> GetAllBookingsAsync(AdminBookingsRequestDto f)
        {
            var page = AdminPaging.NormalizePage(f.Page);
            var desc = !string.Equals(f.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);

            var baseQuery = _context.bookings.AsNoTracking()
                .Where(b => b.status == BookingStatus.Confirmed || b.status == BookingStatus.Cancelled);

            var entities = await ApplyFilters(baseQuery, f)
                .Include(b => b.space).ThenInclude(s => s.user)
                .Include(b => b.user)
                .Include(b => b.vehicle)
                .Include(b => b.slot)
                .ToListAsync();

            var refundedIds = await GetFullyRefundedBookingIdsAsync();

            var rows = entities
                .Select(b => new BookingRow(b, BookingMapper.ToAdminStatus(b, refundedIds.Contains(b.id))))
                .ToList();

            var counts = new AdminBookingCountsDto
            {
                All = rows.Count,
                Upcoming = rows.Count(r => r.Status == ComputedBookingStatus.Upcoming),
                Active = rows.Count(r => r.Status == ComputedBookingStatus.Active),
                Completed = rows.Count(r => r.Status == ComputedBookingStatus.Completed),
                Cancelled = rows.Count(r => r.Status == ComputedBookingStatus.Cancelled),
                Refunded = rows.Count(r => r.Status == ComputedBookingStatus.Refunded)
            };

            IEnumerable<BookingRow> filtered = rows;
            if (TryParseStatus(f.Status, out var wanted))
                filtered = rows.Where(r => r.Status == wanted);

            var ordered = Sort(filtered, f.SortBy, desc).ThenBy(r => r.B.id).ToList();
            var total = ordered.Count;

            return new AdminBookingsPageDto
            {
                Data = ordered.Skip(AdminPaging.Skip(page)).Take(AdminPaging.PageSize)
                    .Select(r => BookingMapper.MapBooking<AdminBookingListItemDto>(r.B, r.Status)).ToList(),
                Page = page,
                Limit = AdminPaging.PageSize,
                Total = total,
                TotalPages = AdminPaging.TotalPages(total),
                Counts = counts
            };
        }

        public async Task<AdminBookingDetailDto?> GetBookingByIdAsync(Guid id)
        {
            var b = await _context.bookings.AsNoTracking()
                .Include(x => x.space).ThenInclude(s => s.user)
                .Include(x => x.user)
                .Include(x => x.vehicle)
                .Include(x => x.slot)
                .Include(x => x.payments)
                .FirstOrDefaultAsync(x => x.id == id &&
                    (x.status == BookingStatus.Confirmed || x.status == BookingStatus.Cancelled));

            if (b == null) return null;

            var refunds = await _context.booking_refunds.AsNoTracking().Where(r => r.booking_id == id).ToListAsync();
            var refundPaidBack = refunds.Count > 0 && refunds.All(r => r.status == RefundStatus.refunded);

            var dto = BookingMapper.MapBooking<AdminBookingDetailDto>(b, BookingMapper.ToAdminStatus(b, refundPaidBack));

            dto.DriverEmail = b.user?.email;
            dto.SpaceAddress = b.space_address;
            dto.OwnerMobile = b.space?.user?.mobile_number;
            dto.OwnerEmail = b.space?.user?.email;
            dto.Payments = b.payments
                .OrderBy(p => p.created_at)
                .Select(p => new AdminBookingPaymentDto
                {
                    Id = p.id,
                    Type = p.payment_type,
                    Status = p.status.ToString().ToLowerInvariant(),
                    BasePrice = p.base_price,
                    HostCommission = p.host_commission,
                    PlatformFee = p.platform_fee,
                    Gst = p.gst_amount,
                    HostPayout = p.host_payout,
                    TotalPayable = p.total_payable,
                    RefundAmount = p.refund_amount,
                    CreatedAt = p.created_at,
                    VerifiedAt = p.verified_at
                })
                .ToList();
            dto.CancelledAt = b.cancelled_at;
            dto.CancellationReason = b.cancellation_reason;
            dto.IsCancelledByAdmin = b.is_cancelled_by_admin;

            if (b.cancelled_by.HasValue)
            {
                dto.CancelledByName = await _context.profiles.AsNoTracking()
                    .Where(p => p.user_id == b.cancelled_by.Value)
                    .Select(p => p.full_name)
                    .FirstOrDefaultAsync();
            }

            if (refunds.Count > 0)
            {
                dto.RefundAmount = refunds.Sum(r => r.amount);
                dto.RefundStatus = refunds.Any(r => r.status == RefundStatus.pending) ? RefundStatus.pending : RefundStatus.refunded;
            }

            return dto;
        }

        public async Task<List<string>> GetBookingCitiesForUserAsync()
        {
            var bookingCities = await _context.bookings.AsNoTracking()
                .Where(b => b.status == BookingStatus.Confirmed || b.status == BookingStatus.Cancelled)
                .Select(b => b.space_city)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            return bookingCities;
        }

        public async Task<AdminPagedDto<AdminBookableSpaceDto>> GetAllAvailableSpacesForBookingAsync(string? search, int page)
        {
            page = AdminPaging.NormalizePage(page);

            var query = _context.parking_spaces.AsNoTracking()
                .Where(s => s.available && s.listing_status == "approved" &&
                            _context.parking_slots.Any(sl => sl.space_id == s.id && sl.is_active));

            if (!string.IsNullOrWhiteSpace(search))
            {
                var like = $"%{search.Trim()}%";
                query = query.Where(s =>
                    EF.Functions.ILike(s.title, like) ||
                    EF.Functions.ILike(s.city.name, like) ||
                    EF.Functions.ILike(s.address, like));
            }

            var total = await query.CountAsync();

            var spaces = await query
                .OrderBy(s => s.title).ThenBy(s => s.id)
                .Skip(AdminPaging.Skip(page))
                .Take(AdminPaging.PageSize)
                .Select(s => new { s.id, s.title, s.address, City = s.city.name, s.timezone, s.price_per_hour, s.price_per_day })
                .ToListAsync();

            var ids = spaces.Select(s => s.id).ToList();

            var typesBySpace = (await _context.parking_slots.AsNoTracking()
                    .Where(sl => ids.Contains(sl.space_id) && sl.is_active)
                    .Select(sl => new { sl.space_id, sl.vehicle_type })
                    .Distinct()
                    .ToListAsync())
                .GroupBy(x => x.space_id)
                .ToDictionary(g => g.Key, g => g.Select(x => x.vehicle_type.ToString().ToLowerInvariant()).ToList());

            return new AdminPagedDto<AdminBookableSpaceDto>
            {
                Data = spaces.Select(s => new AdminBookableSpaceDto
                {
                    Id = s.id,
                    Title = s.title,
                    Address = s.address,
                    City = s.City,
                    Timezone = s.timezone ?? "Asia/Kolkata",
                    PricePerHour = s.price_per_hour,
                    PricePerDay = s.price_per_day,
                    VehicleTypes = typesBySpace.TryGetValue(s.id, out var t) ? t : new List<string>()
                }).ToList(),
                Page = page,
                Limit = AdminPaging.PageSize,
                Total = total,
                TotalPages = AdminPaging.TotalPages(total)
            };
        }

        public async Task<List<AdminUserVehicleDto>?> GetUserVehiclesAsync(
            Guid userId, Guid? spaceId, DateOnly? date, TimeOnly? startTime, TimeOnly? endTime)
        {
            if (!await _context.profiles.AnyAsync(p => p.user_id == userId)) return null;

            var vehicles = await _context.vehicles.AsNoTracking()
                .Where(v => v.user_id == userId)
                .OrderBy(v => v.registration_number)
                .ToListAsync();

            var booked = new HashSet<Guid>();
            if (spaceId.HasValue && date.HasValue && startTime.HasValue && endTime.HasValue)
            {
                var availability = await _bookingRepository.GetAvailableSpacesForBookingAsync(
                    spaceId.Value, date.Value, startTime.Value, endTime.Value);
                booked = availability.BookedVehicleIds.ToHashSet();
            }

            return vehicles.Select(v => new AdminUserVehicleDto
            {
                Id = v.id,
                VehicleType = v.vehicle_type.ToString().ToLowerInvariant(),
                BrandModel = v.brand_model,
                RegistrationNumber = v.registration_number,
                IsBooked = booked.Contains(v.id)
            }).ToList();
        }

        public async Task<List<AdminSlotDto>?> GetAvailableBookableSlotsAsync(
            Guid spaceId, DateOnly date, TimeOnly startTime, TimeOnly endTime, VehicleType vehicleType)
        {
            if (!await _context.parking_spaces.AnyAsync(s => s.id == spaceId)) return null;

            var availability = await _bookingRepository.GetAvailableSpacesForBookingAsync(spaceId, date, startTime, endTime);

            var slots = await _context.parking_slots.AsNoTracking()
                .Where(s => s.space_id == spaceId && s.is_active && s.vehicle_type == vehicleType)
                .ToListAsync();

            return slots
                .Where(s => !availability.BookedSlotIds.Contains(s.id))
                .OrderBy(s => SlotKey(s.label))
                .Select(s => new AdminSlotDto { Id = s.id, Label = s.label, VehicleType = s.vehicle_type.ToString().ToLowerInvariant() })
                .ToList();
        }

        public async Task<(string? Error, string? Message, AdminPricePreviewDto? Result)> PreviewPriceAsync(
            Guid spaceId, DateOnly date, TimeOnly startTime, TimeOnly endTime, bool isFullDay)
        {
            var space = await _context.parking_spaces.AsNoTracking().FirstOrDefaultAsync(s => s.id == spaceId);
            if (space == null) return ("SPACE_NOT_FOUND", "Parking space not found.", null);
            if (endTime <= startTime) return ("INVALID_DURATION", "End time must be after start time.", null);

            var minutes = (int)(endTime.ToTimeSpan() - startTime.ToTimeSpan()).TotalMinutes;
            var rates = await _pricingSettings.GetCurrentAsync() ?? throw new InvalidDataException("pricing is not configured. Please add the details ");
            var pricing = PricingCalculator.Calculate(rates, PricingCalculator.CalculateBasePrice(space, date, minutes, isFullDay));

            return (null, null, new AdminPricePreviewDto
            {
                DurationMinutes = minutes,
                BasePrice = pricing.BasePrice,
                ServiceFee = pricing.ServiceFee,
                Gst = pricing.Gst,
                HostCommission = pricing.HostCommission,
                HostPayout = pricing.HostPayout,
                TotalPayable = pricing.TotalPayable
            });
        }

        public async Task<(string? Error, string? Message, CreateBookingResultDto? Result)> CreateBookingForUserAsync(AdminCreateBookingRequestDto dto)
        {
            var profile = await _context.profiles.AsNoTracking().FirstOrDefaultAsync(p => p.user_id == dto.UserId);
            if (profile == null) return ("USER_NOT_FOUND", "User not found.", null);
            if (!string.Equals(profile.current_status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
                return ("USER_BLOCKED", "This user's account is blocked.", null);

            var space = await _context.parking_spaces.AsNoTracking()
                .Include(s => s.city)
                .FirstOrDefaultAsync(s => s.id == dto.SpaceId);
            if (space == null || !space.available || space.listing_status != "approved")
                return ("SPACE_NOT_AVAILABLE", "This space is not available for booking.", null);

            if (space.user_id == dto.UserId)
                return ("SPACE_OWNED_BY_USER", "A host cannot book their own parking space.", null);

            var vehicle = await _context.vehicles.AsNoTracking()
                .FirstOrDefaultAsync(v => v.id == dto.VehicleId && v.user_id == dto.UserId);
            if (vehicle == null) return ("VEHICLE_NOT_FOUND", "Selected vehicle was not found for this user.", null);

            if (!space.vehicle_types.Contains(vehicle.vehicle_type.ToString().ToLowerInvariant()))
                return ("VEHICLE_TYPE_NOT_SUPPORTED", "This space does not support the selected vehicle type.", null);

            var minutes = (int)(dto.EndTime.ToTimeSpan() - dto.StartTime.ToTimeSpan()).TotalMinutes;
            if (minutes < MinDurationMinutes || dto.EndTime > new TimeOnly(23, 59))
                return ("INVALID_DURATION", "A booking must be at least 30 minutes and end by 23:59.", null);

            if (dto.BookingDate.ToDateTime(dto.StartTime) < NowInSpaceTimezone(space.timezone))
                return ("PAST_TIME_NOT_ALLOWED", "The start time is in the past.", null);

            if (!dto.SlotId.HasValue) return ("SLOT_REQUIRED", "Please select a parking slot.", null);

            var slot = await _context.parking_slots.AsNoTracking().FirstOrDefaultAsync(s => s.id == dto.SlotId.Value);
            if (slot == null || slot.space_id != space.id || !slot.is_active || slot.vehicle_type != vehicle.vehicle_type)
                return ("SLOT_INVALID", "The selected slot is not valid for this space and vehicle.", null);

            var availability = await _bookingRepository.GetAvailableSpacesForBookingAsync(dto.SpaceId, dto.BookingDate, dto.StartTime, dto.EndTime);

            if (availability.BookedVehicleIds.Contains(dto.VehicleId))
                return ("VEHICLE_CONFLICT", "This vehicle already has a booking in this time range.", null);

            if (availability.BookedSlotIds.Contains(dto.SlotId.Value))
                return ("SLOT_CONFLICT", "This slot was just booked. Please choose another.", null);

            var rates = await _pricingSettings.GetCurrentAsync() ?? throw new InvalidDataException("pricing is not configured. Please add the details ");
            var pricing = PricingCalculator.Calculate(rates, PricingCalculator.CalculateBasePrice(space, dto.BookingDate, minutes, dto.IsFullDay));

            var (newBooking, newPayment) = BookingMapper.MapCreateBooking(
                dto.UserId,
                space,
                new CreateBookingRequestDto
                {
                    SpaceId = dto.SpaceId,
                    BookingDate = dto.BookingDate,
                    StartTime = dto.StartTime,
                    EndTime = dto.EndTime,
                    IsFullDay = dto.IsFullDay,
                    VehicleId = dto.VehicleId,
                    VehicleType = vehicle.vehicle_type,
                    SlotId = dto.SlotId
                },
                minutes,
                pricing,
                _paymentGateway,
                isCreatedByAdmin: true
            );

            await _bookingRepository.AddBookingWithPaymentAsync(newBooking, newPayment);

            return (null, null, new CreateBookingResultDto
            {
                Success = true,
                BookingId = newBooking.id,
                PaymentId = newPayment.id,
                TotalPayable = pricing.TotalPayable
            });
        }

        public async Task<(string? Error, string? Message, AdminCancelBookingResultDto? Result)> CancelBookingAsync(
            Guid adminUserId, Guid bookingId, string? reason, bool fullRefund)
        {
            reason = reason?.Trim();
            if (string.IsNullOrWhiteSpace(reason) || reason.Length < 10)
                return ("INVALID_INPUT", "A reason of at least 10 characters is required.", null);
            if (reason.Length > 500)
                return ("INVALID_INPUT", "Reason must be 500 characters or fewer.", null);

            var b = await _context.bookings.Include(x => x.space).FirstOrDefaultAsync(x => x.id == bookingId);
            if (b == null) return ("BOOKING_NOT_FOUND", "Booking not found.", null);

            var computed = BookingStatusCalculator.Compute(b, b.space?.timezone);
            if (b.status != BookingStatus.Confirmed ||
                (computed != ComputedBookingStatus.Upcoming && computed != ComputedBookingStatus.Active))
                return ("BOOKING_NOT_CANCELLABLE", "Only upcoming or in-progress bookings can be cancelled.", null);

            var paid = await _bookingRepository.GetPaidPaymentsForBookingAsync(b.id);
            var percent = fullRefund ? 100 : RefundPolicy.Percent(RefundPolicy.HoursBeforeStart(b, b.space?.timezone));

            decimal refund;
            
            try
            {
                refund = await _bookingRepository.CancelBookingAsync(b, paid, percent, adminUserId, byAdmin: true, reason: reason);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                return ("BOOKING_NOT_CANCELLABLE", "This booking was already cancelled.", null);
            }

            return (null, null, new AdminCancelBookingResultDto
            {
                BookingId = b.id,
                RefundPercent = percent,
                RefundAmount = refund,
                RefundStatus = refund > 0 ? RefundStatus.pending : null,
                Message = refund > 0
                    ? $"Booking cancelled. A refund of ₹{refund:0.##} is waiting to be processed."
                    : "Booking cancelled. No refund is due."
            });
        }

        private static DateTime NowInSpaceTimezone(string? timezoneId)
        {
            TimeZoneInfo tz;
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(timezoneId ?? "Asia/Kolkata"); }
            catch { tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }

            var n = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            return new DateTime(n.Year, n.Month, n.Day, n.Hour, n.Minute, 0);
        }

        private static IQueryable<booking> ApplyFilters(IQueryable<booking> q, AdminBookingsRequestDto f)
        {
            if (!string.IsNullOrWhiteSpace(f.Search))
            {
                var term = f.Search.Trim();
                var like = $"%{term}%";
                var idPrefix = (term.StartsWith("BK-", StringComparison.OrdinalIgnoreCase) ? term[3..] : term)
                    .ToLowerInvariant() + "%";

                q = q.Where(b =>
                    EF.Functions.ILike(b.id.ToString(), idPrefix) ||
                    EF.Functions.ILike(b.space_title, like) ||
                    EF.Functions.ILike(b.space_city, like) ||
                    (b.user.full_name != null && EF.Functions.ILike(b.user.full_name, like)) ||
                    (b.user.mobile_number != null && EF.Functions.ILike(b.user.mobile_number, like)) ||
                    (b.user.email != null && EF.Functions.ILike(b.user.email, like)) ||
                    (b.vehicle != null && b.vehicle.registration_number != null &&
                        EF.Functions.ILike(b.vehicle.registration_number, like)) ||
                    (b.space.user.full_name != null && EF.Functions.ILike(b.space.user.full_name, like)));
            }

            if (!string.IsNullOrWhiteSpace(f.City))
            {
                var city = f.City.Trim().ToLower();
                q = q.Where(b => b.space_city.ToLower() == city);
            }

            if (Enum.TryParse<VehicleType>(f.VehicleType, true, out var vehicleType))
                q = q.Where(b => b.vehicle_type == vehicleType);

            if (f.DateFrom.HasValue) q = q.Where(b => b.booking_date >= f.DateFrom.Value);
            if (f.DateTo.HasValue) q = q.Where(b => b.booking_date <= f.DateTo.Value);

            return q;
        }

        private static bool TryParseStatus(string? value, out ComputedBookingStatus status)
        {
            status = default;
            return !string.IsNullOrWhiteSpace(value)
                && !value.Equals("all", StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse(value, true, out status)
                && Enum.IsDefined(status);
        }

        private static IOrderedEnumerable<BookingRow> By<TKey>(
            IEnumerable<BookingRow> src, Func<BookingRow, TKey> key, bool desc, IComparer<TKey>? cmp = null) =>
            desc ? src.OrderByDescending(key, cmp) : src.OrderBy(key, cmp);

        private static IOrderedEnumerable<BookingRow> Sort(IEnumerable<BookingRow> rows, string? sortBy, bool desc)
        {
            var text = StringComparer.OrdinalIgnoreCase;

            return (sortBy ?? string.Empty).ToLowerInvariant() switch
            {
                "createdat" => By(rows, r => r.B.created_at, desc),
                "driver" => By(rows, r => r.B.user?.full_name ?? string.Empty, desc, text),
                "vehicle" => By(rows, r => r.B.vehicle?.registration_number ?? string.Empty, desc, text),
                "space" => By(rows, r => r.B.space_title, desc, text),
                "owner" => By(rows, r => r.B.space?.user?.full_name ?? string.Empty, desc, text),
                "city" => By(rows, r => r.B.space_city, desc, text),
                "slot" => By(rows, r => SlotKey(r.B.slot?.label), desc),
                "amount" => By(rows, r => r.B.total_price, desc),
                "status" => By(rows, r => StatusRank(r.Status), desc),
                _ => By(rows, r => StartInstant(r.B), desc)
            };
        }

        private static DateTime StartInstant(booking b) =>
            b.booking_date?.ToDateTime(b.start_time ?? TimeOnly.MinValue) ?? DateTime.MinValue;

        private static int StatusRank(ComputedBookingStatus s) => s switch
        {
            ComputedBookingStatus.Active => 0,
            ComputedBookingStatus.Upcoming => 1,
            ComputedBookingStatus.Completed => 2,
            ComputedBookingStatus.Cancelled => 3,
            _ => 4                                  
        };

        private static (string Prefix, int Number) SlotKey(string? label)
        {
            if (string.IsNullOrEmpty(label)) return (string.Empty, 0);
            var i = label.Length;
            while (i > 0 && char.IsDigit(label[i - 1])) i--;
            return (label[..i].ToUpperInvariant(), int.TryParse(label[i..], out var n) ? n : 0);
        }

        private async Task<HashSet<Guid>> GetFullyRefundedBookingIdsAsync(Guid? customerId = null)
        {
            var refunds = _context.booking_refunds.AsNoTracking().AsQueryable();
            if (customerId.HasValue) refunds = refunds.Where(r => r.user_id == customerId.Value);

            var stillPending = refunds.Where(r => r.status == RefundStatus.pending).Select(r => r.booking_id);

            var ids = await refunds
                .Where(r => r.status == RefundStatus.refunded && !stillPending.Contains(r.booking_id))
                .Select(r => r.booking_id).Distinct().ToListAsync();

            return ids.ToHashSet();
        }
    }
}
