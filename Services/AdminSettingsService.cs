using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Mappers;
using ParkMitra_BE.Models;
using ParkMitra_BE.Repositories;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace ParkMitra_BE.Services;

public class AdminSettingsService
{
    private static readonly Regex CinRx = new(@"^[LU]\d{5}[A-Z]{2}\d{4}[A-Z]{3}\d{6}$", RegexOptions.Compiled);
    private static readonly Regex GstinRx = new(@"^\d{2}[A-Z]{5}\d{4}[A-Z][1-9A-Z]Z[0-9A-Z]$", RegexOptions.Compiled);
    private static readonly Regex PinRx = new(@"^[1-9]\d{5}$", RegexOptions.Compiled);
    private static readonly Regex PhoneRx = new(@"^\+?[0-9][0-9 \-]{7,17}$", RegexOptions.Compiled);

    private readonly ApplicationDbContext _context;
    private readonly PricingSettingsRepository _pricingRepository;
    private readonly LocationRepository _locationRepository;

    public AdminSettingsService(
        ApplicationDbContext context,
        PricingSettingsRepository pricingRepository,
        LocationRepository locationRepository)
    {
        _context = context;
        _pricingRepository = pricingRepository;
        _locationRepository = locationRepository;
    }

    public async Task<AdminPricingDto?> GetPricingAsync()
    {
        var row = await _pricingRepository.GetCurrentAsync();
        if (row == null) return null;

        var names = await GetNamesAsync(new[] { row.changed_by });
        return SettingsMapper.ToPricingDto(row, NameOf(names, row.changed_by));
    }

    public async Task<(string? Error, string? Message, AdminPricingDto? Pricing)> UpdatePricingAsync(
        Guid adminId, AdminPricingUpdateDto dto)
    {
        var reason = dto.Reason?.Trim() ?? string.Empty;
        if (reason.Length < 10 || reason.Length > 500)
            return ("INVALID_INPUT", "A reason of 10 to 500 characters is required.", null);

        if (!IsPercent(dto.HostCommissionPercent) || !IsPercent(dto.ServiceFeePercent) || !IsPercent(dto.GstPercent))
            return ("INVALID_INPUT", "Percentages must be between 0 and 100 with at most 2 decimals.", null);

        if (dto.GstEnabled && !dto.ServiceFeeEnabled)
            return ("INVALID_INPUT", "GST applies to the service fee, so turn the service fee on first.", null);

        var fee = dto.ServiceFeeEnabled ? dto.ServiceFeePercent : 0m;
        var gst = dto.GstEnabled ? dto.GstPercent : 0m;

        var current = await _pricingRepository.GetCurrentAsync();
        if (current != null
            && current.host_commission_percent == dto.HostCommissionPercent
            && current.service_fee_enabled == dto.ServiceFeeEnabled && current.service_fee_percent == fee
            && current.gst_enabled == dto.GstEnabled && current.gst_percent == gst)
            return ("NO_CHANGES", "These values are already in use.", null);

        var row = new pricing_setting
        {
            host_commission_percent = dto.HostCommissionPercent,
            service_fee_enabled = dto.ServiceFeeEnabled,
            service_fee_percent = fee,
            gst_enabled = dto.GstEnabled,
            gst_percent = gst,
            reason = reason,
            changed_by = adminId,
            changed_at = DateTime.UtcNow
        };

        await _pricingRepository.AddAsync(row);

        var names = await GetNamesAsync(new Guid?[] { adminId });
        return (null, null, SettingsMapper.ToPricingDto(row, NameOf(names, adminId)));
    }

    public async Task<AdminPagedDto<AdminPricingHistoryItemDto>> GetPricingHistoryAsync(int page)
    {
        page = AdminPaging.NormalizePage(page);
        var total = await _pricingRepository.CountAsync();

        var rows = await _pricingRepository.GetHistoryAsync(AdminPaging.Skip(page), AdminPaging.PageSize + 1);
        var shown = rows.Take(AdminPaging.PageSize).ToList();
        var names = await GetNamesAsync(shown.Select(r => r.changed_by));

        return new AdminPagedDto<AdminPricingHistoryItemDto>
        {
            Data = shown.Select((r, i) => new AdminPricingHistoryItemDto
            {
                Id = r.id,
                Version = "s" + r.id,
                Values = SettingsMapper.ToPricingValues(r),
                Previous = i + 1 < rows.Count ? SettingsMapper.ToPricingValues(rows[i + 1]) : null,
                Reason = r.reason,
                ChangedBy = r.changed_by,
                ChangedByName = NameOf(names, r.changed_by),
                ChangedAt = r.changed_at
            }).ToList(),
            Page = page,
            Limit = AdminPaging.PageSize,
            Total = total,
            TotalPages = AdminPaging.TotalPages(total)
        };
    }

    public async Task<AdminCompanyDto> GetCompanyAsync()
    {
        var row = await _context.company_settings.AsNoTracking().FirstOrDefaultAsync(c => c.id == 1);
        if (row == null) return new AdminCompanyDto { IsConfigured = false };

        var names = await GetNamesAsync(new Guid?[] { row.updated_by });
        return SettingsMapper.ToCompanyDto(row, NameOf(names, row.updated_by));
    }

    public async Task<(string? Error, string? Message, AdminCompanyDto? Company)> UpdateCompanyAsync(
        Guid adminId, AdminCompanyUpdateDto dto)
    {
        var legal = dto.LegalName?.Trim() ?? string.Empty;
        var cin = (dto.Cin ?? string.Empty).Trim().ToUpperInvariant();
        var gstin = (dto.Gstin ?? string.Empty).Trim().ToUpperInvariant();
        var address = dto.Address?.Trim() ?? string.Empty;
        var pin = dto.Pincode?.Trim() ?? string.Empty;
        var email = dto.SupportEmail?.Trim() ?? string.Empty;
        var phone = dto.SupportPhone?.Trim() ?? string.Empty;
        var website = string.IsNullOrWhiteSpace(dto.Website) ? null : dto.Website.Trim();

        if (legal.Length < 3 || legal.Length > 150)
            return ("INVALID_INPUT", "Legal name must be 3 to 150 characters.", null);
        if (!CinRx.IsMatch(cin))
            return ("INVALID_INPUT", "CIN must be 21 characters, for example U63090KA2024PTC184920.", null);
        if (!GstinRx.IsMatch(gstin))
            return ("INVALID_INPUT", "GSTIN must be 15 characters, for example 29AAACP1234M1Z5.", null);
        if (address.Length < 5 || address.Length > 250)
            return ("INVALID_INPUT", "Address must be 5 to 250 characters.", null);
        if (!PinRx.IsMatch(pin))
            return ("INVALID_INPUT", "PIN code must be 6 digits.", null);
        if (!IsEmail(email))
            return ("INVALID_INPUT", "Enter a valid support email.", null);
        if (!PhoneRx.IsMatch(phone))
            return ("INVALID_INPUT", "Enter a valid support phone number.", null);
        if (website != null && !(website.Length <= 2048
                && Uri.TryCreate(website, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps))
            return ("INVALID_INPUT", "Website must be a full https:// address.", null);

        var stateName = dto.State?.Trim().ToLower() ?? string.Empty;
        var cityName = dto.City?.Trim().ToLower() ?? string.Empty;

        var states = await _locationRepository.GetActiveStatesAsync();

        var selectedState = states.FirstOrDefault(s => s.name.ToLower() == stateName);
        if (selectedState == null)
            return ("INVALID_INPUT", "Choose a valid state and a city that belongs to it.", null);

        var cities = await _locationRepository.GetActiveCitiesByStateIdAsync(selectedState.id);
        var selectedCity = cities.FirstOrDefault(c =>
            c.name.ToLower() == cityName);

        if (selectedCity == null)
            return ("INVALID_INPUT", "Choose a valid state and a city that belongs to it.", null);

        var place = new
        {
            State = selectedState.name,
            City = selectedCity.name
        };

        var row = await _context.company_settings.FirstOrDefaultAsync(c => c.id == 1);
        if (row == null)
        {
            row = new company_setting { id = 1 };
            _context.company_settings.Add(row);
        }

        row.legal_name = legal;
        row.cin = cin;
        row.gstin = gstin;
        row.address = address;
        row.state_name = place.State;
        row.city_name = place.City;
        row.pincode = pin;
        row.support_email = email;
        row.support_phone = phone;
        row.website = website;
        row.updated_by = adminId;
        row.updated_at = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var names = await GetNamesAsync(new Guid?[] { adminId });
        return (null, null, SettingsMapper.ToCompanyDto(row, NameOf(names, adminId)));
    }


    public async Task<List<string>> GetStatesAsync()
    {
        var states = await _locationRepository.GetActiveStatesAsync();
        return states.Select(s => s.name).ToList();
    }

    public async Task<List<string>> GetCitiesAsync(string? state)
    {
        var stateName = state?.Trim().ToLower();
        if (string.IsNullOrEmpty(stateName))
            return new List<string>();

        var cities = await _locationRepository.GetActiveCitiesByStateNameAsync(stateName);
        return cities.Select(c => c.name).ToList();
    }

    // ===== Helpers =====

    private static bool IsPercent(decimal v) => v >= 0 && v <= 100 && decimal.Round(v, 2) == v;

    private static bool IsEmail(string s)
    {
        if (s.Length is 0 or > 254) return false;
        try { return new MailAddress(s).Address == s; } catch { return false; }
    }

    private async Task<Dictionary<Guid, string?>> GetNamesAsync(IEnumerable<Guid?> ids)
    {
        var list = ids.Where(i => i.HasValue).Select(i => i!.Value).Distinct().ToList();
        if (list.Count == 0) return new Dictionary<Guid, string?>();

        return await _context.profiles.AsNoTracking()
            .Where(p => list.Contains(p.user_id))
            .ToDictionaryAsync(p => p.user_id, p => (string?)p.full_name);
    }

    private static string? NameOf(Dictionary<Guid, string?> names, Guid? id) =>
        id.HasValue ? names.GetValueOrDefault(id.Value) : null;
}