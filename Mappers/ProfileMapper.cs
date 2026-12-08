using ParkMitra_BE.DTOs.Settings.Admin;

namespace ParkMitra_BE.Mappers
{
    public class ProfileMapper
    {
        public static AdminProfileDto Map(Guid id, string? name, string? email, string? mobile, bool phoneVerified, string role) => new()
        {
            UserId = id,
            FullName = name ?? string.Empty,
            Email = email ?? string.Empty,
            MobileNumber = mobile,
            PhoneVerified = phoneVerified,
            Role = role
        };
    }
}
