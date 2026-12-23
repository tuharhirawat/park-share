using Microsoft.AspNetCore.Mvc;
using ParkMitra_BE.Enums;
using ParkMitra_BE.Services;

namespace ParkMitra_BE.Controllers.Admin;

[ApiController]
[Route("api/admin/thirdpartyauth")]
public class AdminThirdPartyAuthController : ControllerBase
{
    private readonly ThirdPartyAuthService _thirdPartyAuthService;
    private readonly CookieService _cookieService;
    private readonly IConfiguration _configuration;
    private readonly AdminAuthorizationService _adminAuthorizationService;

    public AdminThirdPartyAuthController(
        ThirdPartyAuthService thirdPartyAuthService,
        CookieService cookieService,
        IConfiguration configuration,
        AdminAuthorizationService adminAuthorizationService)
    {
        _thirdPartyAuthService = thirdPartyAuthService;
        _cookieService = cookieService;
        _configuration = configuration;
        _adminAuthorizationService = adminAuthorizationService;
    }

    [HttpGet("{provider}/login")]
    public IActionResult Login(string provider, [FromQuery] string? redirectTo)
    {
        if (!_configuration.GetValue<bool>("LoginMethods:Admin:GoogleLoginEnabled"))
            return BackToLogin("Google sign-in is turned off. Please continue with any other method.");

        var backendBaseUrl = _configuration["Application:BackendBaseUrl"]!;
        var callbackUrl = $"{backendBaseUrl}/api/admin/thirdpartyauth/callback";

        var result = _thirdPartyAuthService.BuildAdminLoginRedirect(provider, callbackUrl, redirectTo);

        return result.Success
            ? Redirect(result.RedirectUrl!)
            : BackToLogin(result.Message ?? "This sign-in method is not available.");
    }

    [HttpGet("callback")]
    public async Task<IActionResult> Callback([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? provider)
    {
        var (accessToken, expiresIn, redirectTo, message) =
            await _thirdPartyAuthService.ExchangeAdminCodeAsync(code, state, provider);

        if (accessToken == null)
            return BackToLogin(message ?? "Google sign-in failed.");

        var access = await _adminAuthorizationService.CheckAccessAsync(accessToken);

        if (access.Status != AdminAccessStatus.granted)
            return BackToLogin(access.Status switch
            {
                AdminAccessStatus.blocked => "Your account is not active. Please contact support.",
                AdminAccessStatus.unauthenticated => "Unable to authenticate your account.",
                _ => "You do not have permission to access the Admin Portal."
            });

        var adminFrontendBaseUrl = _configuration["Application:AdminFrontendBaseUrl"]!;

        _cookieService.SetAdminAuthCookie(Response, accessToken, expiresIn);

        var query = string.IsNullOrEmpty(redirectTo) 
            ? "" 
            : $"?redirectTo={Uri.EscapeDataString(redirectTo)}";

        return Redirect($"{adminFrontendBaseUrl.TrimEnd('/')}/auth/callback{query}");
    }

    [HttpGet("error")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error([FromQuery] string? key)
    {
        var message = string.IsNullOrWhiteSpace(key)
            ? null : _thirdPartyAuthService.ConsumeAdminError(key);

        return message == null
            ? NotFound(new
            {
                Success = false,
                Message = "Google sign-in failed. Please try again."
            })
            : Ok(new
            {
                Success = true,
                Message = message
            });
    }

    private IActionResult BackToLogin(string message)
    {
        var adminFrontendBaseUrl = _configuration["Application:AdminFrontendBaseUrl"]!;
        var key = _thirdPartyAuthService.SaveAdminError(message);

        return Redirect($"{adminFrontendBaseUrl.TrimEnd('/')}/login?error_key={Uri.EscapeDataString(key)}");
    }
}