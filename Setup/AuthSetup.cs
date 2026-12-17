using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;

namespace PortableVoicemail.Setup;

public static class AuthSetup
{
    public static IServiceCollection AddAuthSetup(this IServiceCollection services, IConfiguration configuration)
    {
        var authConfig = configuration.GetSection(AuthConfig.ConfigKey).Get<AuthConfig>();
        
        if (authConfig  is null || authConfig.Enabled == false)
        {
            services.AddAuthorization(options =>
                options.DefaultPolicy = new AuthorizationPolicyBuilder()
                    .RequireAssertion(_ => true)
                    .Build());
        }
        
        services.ConfigureOptions<ConfigureCookieOptions>();
        
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        
        services.AddOptions<AuthConfig>()
            .BindConfiguration(AuthConfig.ConfigKey)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        
        services.AddRateLimiter(options =>
        {
            options.AddSlidingWindowLimiter("login", opt =>
            {
                opt.Window = TimeSpan.FromMinutes(3);
                opt.PermitLimit = 5;
                opt.SegmentsPerWindow = 6;
                opt.QueueLimit = 0;
            });
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });

        return services;
    }
}

public class ConfigureCookieOptions : IConfigureNamedOptions<CookieAuthenticationOptions>
{
    public void Configure(CookieAuthenticationOptions options) =>
        Configure(CookieAuthenticationDefaults.AuthenticationScheme, options);

    public void Configure(string? name, CookieAuthenticationOptions options)
    {
        options.Cookie.Name = "portable-voicemail-auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.LoginPath = new PathString("/auth/login");
        options.LogoutPath = new PathString("/auth/login");
        options.AccessDeniedPath = new PathString("/auth/login");
        options.ExpireTimeSpan = TimeSpan.FromDays(1);
    }
}
