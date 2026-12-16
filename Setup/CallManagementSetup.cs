using PortableVoicemail.Models;
using PortableVoicemail.Services;
using PortableVoicemail.Services.CallManagement;

namespace PortableVoicemail.Setup;

public static class CallManagementSetup
{
    public static IServiceCollection AddCallManagement(this IServiceCollection services)
    {
        services.AddOptions<VoicemailConfig>()
            .BindConfiguration(VoicemailConfig.ConfigKey)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        
        services.AddOptions<VoicemailRateLimitConfig>()
            .BindConfiguration(VoicemailRateLimitConfig.ConfigKey)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<SipConfig>()
            .BindConfiguration(SipConfig.ConfigKey)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        
        services.AddSingleton<IVoicemailCallService, VoicemailCallService>();

        services.AddHostedService<SipBackgroundService>();
        return services;
    }
}
