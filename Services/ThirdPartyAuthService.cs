using ParkMitra_BE.DTOs.Auth;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Infrastructure.Clients;
using ParkMitra_BE.Repositories;
using ParkMitra_BE.Services.Auth;
using System.Text.Json;

namespace ParkMitra_BE.Services
{
    public class ThirdPartyAuthService
    {
        private readonly IAuthProviderClient _supabaseAuthClient;
        private readonly ICodeVerifierStore _verifierStore;
        private readonly CurrentUserService _currentUserService;
        private readonly UserInitializationService _userInitializationService;
        private readonly IConfiguration _config;
        private readonly ProfileRepository _profileRepo;

        public ThirdPartyAuthService(
            IAuthProviderClient supabaseAuthClient,
            ICodeVerifierStore verifierStore,
            CurrentUserService currentUserService,
            UserInitializationService userInitializationService,
            IConfiguration config,
            ProfileRepository profileRepo)
        {
            _supabaseAuthClient = supabaseAuthClient;
            _verifierStore = verifierStore;
            _currentUserService = currentUserService;
            _userInitializationService = userInitializationService;
            _config = config;
            _profileRepo = profileRepo;
        }

        private record OAuthStatePayload(string Verifier, string? RedirectTo);

        private record AdminOAuthStatePayload(string Verifier, string Provider, string? RedirectTo);

        // Only allow same-origin relative paths — never trust an absolute/external URL here.
        // Blocks open-redirect attempts like redirectTo=https://evil.com or //evil.com.
        private static bool IsSafeRedirect(string? redirectTo)
        {
            if (string.IsNullOrWhiteSpace(redirectTo)) return false;
            if (!redirectTo.StartsWith('/')) return false;
            if (redirectTo.StartsWith("//")) return false;                                  
            if (redirectTo.Contains('\\') || redirectTo.Any(char.IsControl)) return false;
            return Uri.TryCreate(redirectTo, UriKind.Relative, out _);
        }

        public (bool Success, string? RedirectUrl, string? Message) BuildLoginRedirect(
            string provider, string callbackBaseUrl, string? redirectTo)
        {
            var allowed = _config.GetSection("OAuth:AllowedProviders").Get<string[]>() ?? Array.Empty<string>();
            if (!allowed.Contains(provider, StringComparer.OrdinalIgnoreCase))
                return (false, null, "Unsupported provider.");

            var state = Guid.NewGuid().ToString("N");
            var (verifier, challenge) = Pkce.Generate();

            var safeRedirect = IsSafeRedirect(redirectTo) ? redirectTo : null;
            var payload = JsonSerializer.Serialize(new OAuthStatePayload(verifier, safeRedirect));
            _verifierStore.Save(state, payload);

            var redirectUri = $"{callbackBaseUrl}?state={state}&provider={provider}";
            var authorizeUrl = _supabaseAuthClient.BuildAuthorizeUrl(provider, challenge, redirectUri);
            return (true, authorizeUrl, null);
        }

        public (bool Success, string? RedirectUrl, string? Message) BuildAdminLoginRedirect( 
            string provider, string callbackBaseUrl, string? redirectTo)
        {
            var allowedProviders = _config
                .GetSection("OAuth:AdminAllowedProviders")
                .Get<string[]>() ?? Array.Empty<string>();

            if (!allowedProviders.Contains(provider, StringComparer.OrdinalIgnoreCase))
                return (false, null, "Unsupported provider.");

            var state = Guid.NewGuid().ToString("N");
            var (verifier, challenge) = Pkce.Generate();

            var safeRedirect = IsSafeRedirect(redirectTo) ? redirectTo : null;
            var payload = JsonSerializer.Serialize(
                new AdminOAuthStatePayload(verifier, provider, safeRedirect));
            _verifierStore.Save(state, payload);

            var redirectUri =
                $"{callbackBaseUrl}?state={Uri.EscapeDataString(state)}" +
                $"&provider={Uri.EscapeDataString(provider)}";

            var authorizeUrl = _supabaseAuthClient.BuildAuthorizeUrl(provider, challenge, redirectUri);
            return (true, authorizeUrl, null);
        }

        public async Task<AuthenticationResponseDto> HandleCallbackAsync(string code, string state, string provider)
        {
            var stored = _verifierStore.Consume(state);
            if (stored == null)
                return new AuthenticationResponseDto { Success = false, Message = "Invalid or expired login attempt." };

            var payload = JsonSerializer.Deserialize<OAuthStatePayload>(stored);
            if (payload == null)
                return new AuthenticationResponseDto { Success = false, Message = "Invalid or expired login attempt." };

            var response = await _supabaseAuthClient.ExchangeOAuthCodeAsync(code, payload.Verifier);
            var responseContent = await response.Content.ReadAsStringAsync();
            
            if (!response.IsSuccessStatusCode)
                return new AuthenticationResponseDto { Success = false, Message = "Third-party sign-in failed." };

            using var doc = JsonDocument.Parse(responseContent);
            var root = doc.RootElement;
            var accessToken = root.GetProperty("access_token").GetString()!;
            var refreshToken = root.GetProperty("refresh_token").GetString()!;
            var expiresIn = root.GetProperty("expires_in").GetInt32();

            var identity = await _currentUserService.GetThirdPartyUserAsync(accessToken, provider);
            if (identity == null || identity.ProviderUserId == null)
                return new AuthenticationResponseDto { Success = false, Message = "Unable to initialize your account." };

            var authProviderEnum = Enum.Parse<AuthProvider>(provider, ignoreCase: true);

            await _userInitializationService.EnsureThirdPartyUserAsync(
                identity.UserId,
                authProviderEnum,
                identity.ProviderUserId,
                identity.Email,
                identity.FullName);

            if (await _profileRepo.IsBlockedAsync(identity.UserId))
                return new AuthenticationResponseDto
                {
                    Success = false,
                    ErrorCode = "ACCOUNT_BLOCKED",
                    Message = "Your account has been blocked. Please contact support."
                };

            return new AuthenticationResponseDto
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresIn = expiresIn,
                RedirectTo = payload.RedirectTo
            };
        }

        public async Task<(string? AccessToken, int ExpiresIn, string? RedirectTo, string? Message)> ExchangeAdminCodeAsync(
            string? code, string? state, string? provider)
        {
            const string failed = "Google sign-in failed. Please try again.";

            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(provider))
                return (null, 0, null, failed);

            var stored = _verifierStore.Consume(state);
            var payload = stored == null ? null : JsonSerializer.Deserialize<AdminOAuthStatePayload>(stored);

            if (payload == null || !string.Equals(payload.Provider, provider, StringComparison.OrdinalIgnoreCase))
                return (null, 0, null, "Invalid or expired login attempt.");

            var response = await _supabaseAuthClient.ExchangeOAuthCodeAsync(code, payload.Verifier);
            if (!response.IsSuccessStatusCode) return (null, 0, null, failed);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var accessToken = document.RootElement.GetProperty("access_token").GetString();
            var expiresIn = document.RootElement.GetProperty("expires_in").GetInt32();

            return string.IsNullOrWhiteSpace(accessToken)
                ? (null, 0, null, "Unable to create login session.")
                : (accessToken, expiresIn, payload.RedirectTo, null);
        }

        private const string AdminErrorPrefix = "admin-error:";

        public string SaveAdminError(string message)
        {
            var key = Guid.NewGuid().ToString("N");
            _verifierStore.Save(AdminErrorPrefix + key, message);
            return key;
        }

        public string? ConsumeAdminError(string key) =>
            _verifierStore.Consume(AdminErrorPrefix + key);            
    }
}