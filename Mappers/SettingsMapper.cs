using ParkMitra_BE.DTOs.Admin;
using ParkMitra_BE.DTOs.Settings.Admin;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Mappers
{
    public static class SettingsMapper
    {
        public static AdminPricingValuesDto ToPricingValues(pricing_setting r) => new()
        {
            HostCommissionPercent = r.host_commission_percent,
            ServiceFeeEnabled = r.service_fee_enabled,
            ServiceFeePercent = r.service_fee_percent,
            GstEnabled = r.gst_enabled,
            GstPercent = r.gst_percent
        };

        public static AdminPricingDto ToPricingDto(pricing_setting r, string? changedByName) => new()
        {
            HostCommissionPercent = r.host_commission_percent,
            ServiceFeeEnabled = r.service_fee_enabled,
            ServiceFeePercent = r.service_fee_percent,
            GstEnabled = r.gst_enabled,
            GstPercent = r.gst_percent,
            Version = "s" + r.id,
            UpdatedAt = r.changed_at,
            UpdatedByName = changedByName
        };

        public static AdminCompanyDto ToCompanyDto(company_setting r, string? updatedByName) => new()
        {
            IsConfigured = true,
            LegalName = r.legal_name,
            Cin = r.cin,
            Gstin = r.gstin,
            Address = r.address,
            State = r.state_name,
            City = r.city_name,
            Pincode = r.pincode,
            SupportEmail = r.support_email,
            SupportPhone = r.support_phone,
            Website = r.website,
            UpdatedAt = r.updated_at,
            UpdatedByName = updatedByName
        };
    }
}