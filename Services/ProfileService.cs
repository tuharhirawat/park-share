using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs;
using ParkMitra_BE.DTOs.Profile;
using ParkMitra_BE.Infrastructure.Clients;
using ParkMitra_BE.Models;

namespace ParkMitra_BE.Services
{
    /// <summary>
    /// Handles profile management and coordinates profile-related
    /// operations between the application database and Supabase
    /// Authentication.
    /// </summary>
    public class ProfileService
    {
        private readonly ApplicationDbContext _context;
        private readonly IAuthProviderClient _supabaseAuthClient;

        public ProfileService(ApplicationDbContext context, IAuthProviderClient supabaseAuthClient)
        {
            _context = context;
            _supabaseAuthClient = supabaseAuthClient;
        }

        public async Task<ProfileDto?> GetByUserIdAsync(Guid userId)
        {
            return await _context.profiles
                .Where(p => p.user_id == userId)
                .Select(p => new ProfileDto
                {
                    UserId = p.user_id,
                    FullName = p.full_name,
                    Email = p.email,
                    MobileNumber = p.mobile_number,
                    IsHost = p.is_host,
                    CurrentStatus = p.current_status
                })
                .FirstOrDefaultAsync();
        }

        public async Task<bool> UpdateProfileAsync(Guid userId, string fullName, string mobileNumber)
        {
            var profile = await _context.profiles.FirstOrDefaultAsync(x => x.user_id == userId);
            if (profile == null) return false;

            var newMobile = string.IsNullOrWhiteSpace(mobileNumber) ? null : mobileNumber.Trim();

            if (newMobile != null)
            {
                var mobileTaken = await _context.profiles.AnyAsync(x => x.mobile_number == newMobile && x.user_id != userId);
                if (mobileTaken) return false;
            }

            if (profile.mobile_number != newMobile)
                profile.is_phone_verified = false;

            profile.full_name = fullName.Trim();
            profile.mobile_number = newMobile;

            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<ApiResponseDto> UpdateEmailAsync(
            Guid userId,
            string accessToken,
            string email
        )
        {
            var normalizedEmail =
                email.Trim().ToLowerInvariant();

            var emailExists =
                await _context.profiles.AnyAsync(x =>
                    x.email != null &&
                    x.email.ToLower() == normalizedEmail &&
                    x.user_id != userId);

            if (emailExists)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "An account already exists with this email."
                };
            }

            var response = await _supabaseAuthClient.UpdateAuthenticatedUserAsync(
                accessToken,
                new
                {
                    email = normalizedEmail
                }
            );

            if (!response.IsSuccessStatusCode)
            {

                return new ApiResponseDto
                {
                    Success = false,
                    Message = "The email could not be updated. Please try again."
                };
            }

            return new ApiResponseDto
            {
                Success = true,
                Message = "A verification email has been sent to your new email address. Your email will be updated after you verify it using the link in that email."
            };
        }

        public async Task<ApiResponseDto> UpdatePasswordAsync(
            Guid userId, string accessToken, bool requireCurrentPassword, string? currentPassword, string newPassword)
        {
            if (requireCurrentPassword)
            {
                if (string.IsNullOrWhiteSpace(currentPassword))
                    return new ApiResponseDto { 
                        Success = false, 
                        Message = "Enter your current password." 
                    };

                if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
                    return new ApiResponseDto { 
                        Success = false, 
                        Message = "Current password and New password cannot be the same" 
                    };

                var email = await _context.profiles.AsNoTracking()
                    .Where(p => p.user_id == userId).Select(p => p.email).FirstOrDefaultAsync();

                var check = await _supabaseAuthClient.AuthenticatePasswordUserAsync(
                    new { 
                        email = email?.Trim().ToLowerInvariant(), 
                        password = currentPassword 
                    });

                if (!check.IsSuccessStatusCode)
                    return new ApiResponseDto { 
                        Success = false, 
                        Message = "The current password is incorrect." 
                    }   ;
            }

            var response = await _supabaseAuthClient.UpdateAuthenticatedUserAsync(accessToken, new { password = newPassword });

            if (!response.IsSuccessStatusCode)
                return new ApiResponseDto { 
                    Success = false, 
                    Message = "The new password was not accepted. Try a stronger password." 
                };

            return new ApiResponseDto 
            { 
                Success = true, 
                Message = "Password updated successfully." 
            };
        }
    }
}