using System.Globalization;
using Microsoft.AspNetCore.Localization;
using PortableVoicemail.Resources;

namespace PortableVoicemail.Setup;

public static class LocalizationSetup
{
    private static readonly CultureInfo[] SupportedCultures =
    {
        new("de"),
        new("en")
    };
    
    public static IServiceCollection AddAppLocalization(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLocalization();
        services.AddSingleton<Translations>();
        
        var language = configuration["DefaultLanguage"] ?? "en";
        var defaultCulture = SupportedCultures.FirstOrDefault(c => c.Name == language) ?? SupportedCultures[1];

        // Global default für alle Threads ohne eigene Culture (z.B. Hintergrund-Services)
        CultureInfo.DefaultThreadCurrentCulture = defaultCulture;
        CultureInfo.DefaultThreadCurrentUICulture = defaultCulture;

        
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.DefaultRequestCulture = new RequestCulture("en");
            options.SupportedCultures = SupportedCultures;
            options.SupportedUICultures = SupportedCultures;
        });

        return services;
    }
}
