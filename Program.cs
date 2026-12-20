using Microsoft.EntityFrameworkCore;
using ParkMitra_BE.Data;
using ParkMitra_BE.Helpers;
using ParkMitra_BE.Infrastructure.Clients;
using ParkMitra_BE.Repositories;
using ParkMitra_BE.Services;
using ParkMitra_BE.Services.Auth;
using System.Text.Json.Serialization;

namespace ParkMitra_BE;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);

        builder.Services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();

        // Business Services
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<ThirdPartyAuthService>();
        builder.Services.AddScoped<CookieService>();
        builder.Services.AddScoped<CurrentUserService>();
        builder.Services.AddScoped<UserInitializationService>();
        builder.Services.AddScoped<ProfileService>();
        builder.Services.AddScoped<HostService>();
        builder.Services.AddScoped<HostPayoutService>();
        builder.Services.AddScoped<ParkingSpaceService>();
        builder.Services.AddScoped<BookingService>();
        builder.Services.AddScoped<VehicleService>();
        builder.Services.AddScoped<ImageUploadService>();
        builder.Services.AddScoped<ReviewService>();
        builder.Services.AddScoped<PaymentService>();
        builder.Services.AddScoped<LocationService>();
        builder.Services.AddScoped<BannerService>();

        // Admin Services
        builder.Services.AddScoped<AdminAuthorizationService>();
        builder.Services.AddScoped<AdminUserService>();
        builder.Services.AddScoped<AdminBookingService>();
        builder.Services.AddScoped<AdminPaymentService>();
        builder.Services.AddScoped<AdminParkingSpaceService>();
        builder.Services.AddScoped<AdminVerificationChecklistService>();
        builder.Services.AddScoped<AdminReviewService>();
        builder.Services.AddScoped<AdminBannerService>();
        builder.Services.AddScoped<AdminDashboardService>();
        builder.Services.AddScoped<AdminSettingsService>();
        builder.Services.AddScoped<AdminTeamService>();
        builder.Services.AddScoped<AdminProfileService>();
        builder.Services.AddScoped<AdminRevenueService>();
        builder.Services.AddScoped<AdminPayoutService>();
        builder.Services.AddScoped<AdminRefundService>();

        // Repositories (shared database logic)
        builder.Services.AddScoped<BookingRepository>();
        builder.Services.AddScoped<PaymentRepository>();
        builder.Services.AddScoped<PricingSettingsRepository>();
        builder.Services.AddScoped<LocationRepository>();
        builder.Services.AddScoped<RevenueRepository>();
        builder.Services.AddScoped<ProfileRepository>();

        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<ICodeVerifierStore, MemoryCodeVerifierStore>();
        builder.Services.AddSingleton<FieldEncryptor>();

        // Infrastructure Clients
        builder.Services.AddScoped<IAuthProviderClient, SupabaseAuthClient>();
        builder.Services.AddScoped<IStorageClient, SupabaseStorageClient>();
        builder.Services.AddScoped<IPaymentGatewayClient, RazorpayClient>();

        // Http Clients
        builder.Services.AddHttpClient();

        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? GetLegacyOrigin(builder.Configuration["FrontendUrl"]);

        if (allowedOrigins.Length == 0)
        {
            throw new InvalidOperationException(
                "At least one frontend origin must be configured in Cors:AllowedOrigins or FrontendUrl.");
        }

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowFrontend",
                policy =>
                {
                    policy
                        .WithOrigins(allowedOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                });
        });

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();

        app.UseCors("AllowFrontend");

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        app.Run();
    }

    private static string[] GetLegacyOrigin(string? frontendUrl)
    {
        return string.IsNullOrWhiteSpace(frontendUrl)
            ? []
            : [frontendUrl];
    }
}
