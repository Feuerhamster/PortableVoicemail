using PortableVoicemail.Models;
using PortableVoicemail.Services;

namespace PortableVoicemail.Setup;

public static class NtfySetup
{
    public static IServiceCollection AddNtfy(this IServiceCollection services)
    {
        services.AddOptions<NtfyConfig>()
            .BindConfiguration(NtfyConfig.ConfigKey)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<INtfyService, NtfyService>();
        return services;
    }
}
