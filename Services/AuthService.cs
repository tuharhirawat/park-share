using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.DTOs.Auth;
using ParkMitra_BE.DTOs.Auth.EmailAuth;
using ParkMitra_BE.Infrastructure.Clients;
using ParkMitra_BE.Repositories;
using System.Text.Json;

namespace ParkMitra_BE.Services
{
    /// <summary>
    /// Handles authentication workflows including signup,
    /// login and validation while delegating all Supabase
    /// communication to the authentication client.
    /// </summary>
    public class AuthService
    {
        private readonly IAuthProviderClient _supabaseAuthClient;
        private readonly ApplicationDbContext _context;
        private readonly CurrentUserService _currentUserService;
        private readonly ProfileRepository _profileRepo;

        public AuthService(
            IAuthProviderClient supabaseAuthClient,
            ApplicationDbContext context,
            CurrentUserService currentUserService,
            ProfileRepository profileRepository)
        {
            _supabaseAuthClient = supabaseAuthClient;
            _context = context;
            _currentUserService = currentUserService;
            _profileRepo = profileRepository;
        }

        public async Task<SignupResponseDto> SignupAsync(SignupRequestDto request)
        {
            if (!request.IsAdult)
            {
                return new SignupResponseDto
                {
                    Success = false,
                    Message = "You must confirm that you are 18 or older."
                };
            }

            var normalizedEmail = request.Email.Trim().ToLowerInvariant();

            var normalizedMobile = request.MobileNumber.Trim();

            var normalizedFullName = request.FullName.Trim();

            var existingProfile = await _context.profiles
                .FirstOrDefaultAsync(x =>
                    (x.email ?? "").ToLower() == normalizedEmail ||
                    x.mobile_number == normalizedMobile);

            if (existingProfile != null)
            {
                return new SignupResponseDto
                {
                    Success = false,
                    Message = "An account already exists with this email or mobile number"
                };
            }

            var signupRequest = new
            {
                email = normalizedEmail,
                password = request.Password,
                data = new
                {
                    full_name = normalizedFullName,
                    mobile_number = normalizedMobile,
                    is_adult = true
                }
            };

            var response = await _supabaseAuthClient.RegisterAuthUserAsync(signupRequest);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                string message;

                if (responseContent.Contains("already registered", StringComparison.OrdinalIgnoreCase))
                    message = "An account already exists with this email or mobile number.";
                else if (responseContent.Contains("password", StringComparison.OrdinalIgnoreCase))
                    message = "Please choose a stronger password.";
                else
                    message = "Unable to create your account. Please try again.";

                return new SignupResponseDto 
                { 
                    Success = false, 
                    Message = message 
                };
            }

            return new SignupResponseDto
            {
                Success = true,
                Message = "Account created successfully. Please verify your email.",
            };
        }

        public async Task<AuthenticationResponseDto> LoginAsync(LoginRequestDto request)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();

            var loginRequest = new
            {
                email = normalizedEmail,
                password = request.Password
            };

            var response = await _supabaseAuthClient.AuthenticatePasswordUserAsync(loginRequest);

            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                if (responseContent.Contains("Email not confirmed"))
                {
                    return new AuthenticationResponseDto
                    {
                        Success = false,
                        Message = "Please verify your email before logging in."
                    };
                }

                if (responseContent.Contains("Invalid login credentials"))
                {
                    return new AuthenticationResponseDto
                    {
                        Success = false,
                        Message = "Invalid email or password."
                    };
                }

                return new AuthenticationResponseDto
                {
                    Success = false,
                    Message = "Unable to log in. Please try again."
                };
            }

            using var document = JsonDocument.Parse(responseContent);

            var root = document.RootElement;

            var accessToken = root.GetProperty("access_token").GetString() ?? "";

            var refreshToken = root.GetProperty("refresh_token").GetString() ?? "";

            var expiresIn = root.GetProperty("expires_in").GetInt32();

            var currentUser = await _currentUserService.GetCurrentUserAsync(accessToken);

            if (currentUser == null)
            {
                var blockedMessage = await GetBlockedMessageAsync(accessToken);

                if (blockedMessage != null)
                    return new AuthenticationResponseDto
                    {
                        Success = false,
                        ErrorCode = "ACCOUNT_BLOCKED",
                        Message = blockedMessage
                    };

                return new AuthenticationResponseDto
                {
                    Success = false,
                    Message = "Unable to initialize your account. Please try again."
                };
            }

            return new AuthenticationResponseDto
            {
                Success = true,
                Message = "Login successful",
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresIn = expiresIn,
            };
        }

        public async Task SetAdultAsync(Guid userId)
        {
            var p = await _context.profiles.FirstOrDefaultAsync(x => x.user_id == userId);
            if (p == null) return;

            p.is_adult = true;
            p.updated_at = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        public async Task<string?> GetBlockedMessageAsync(string accessToken)
        {
            var user = await _currentUserService.LoadAuthenticatedUserAsync(accessToken);
            if (user == null) return null;

            var userId = Guid.Parse(user.Value.GetProperty("id").GetString()!);
            return await _profileRepo.IsBlockedAsync(userId) ? "Your account has been blocked. Please contact support." : null;
        }
    }
}