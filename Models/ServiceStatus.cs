using PortableVoicemail.Services;

namespace PortableVoicemail.Models;

/// <summary>Immutable snapshot of the answering machine's runtime state.</summary>
public record ServiceStatus(SipConfig sip, VoicemailConfig voicemail, VoicemailRateLimitConfig rateLimit, AuthConfig AuthConfig, INtfyService ntfyService, string greetingPath)
{
    // registration
    public bool IsRegistered { get; private set; }
    public string? RegisteredAddress { get; private set; }
    public DateTime? LastRegistrationSuccess { get; private set; }
    public DateTime? NextRegistrationExpected { get; private set; }
    public string? LastError { get; private set; }

    public void SetRegistration(bool registered, string? address, string? lastError)
    {
        var now = DateTime.UtcNow;
        
        this.IsRegistered = registered;
        this.RegisteredAddress = address;
        this.LastError = lastError;
        this.LastRegistrationSuccess = registered ? now : this.LastRegistrationSuccess;
        this.NextRegistrationExpected = registered ? now.AddSeconds(sip.RegistrationExpirySeconds) : null;
    }

    // activity
    public bool CallActive { get; private set; }
    public CallerIdentity? ActiveCaller { get; private set; }
    public DateTime? CallStartedAt { get; private set; }
    
    public void SetCall(bool active, CallerIdentity? caller)
    {
        this.CallActive = active;
        this.ActiveCaller = caller;
        this.CallStartedAt = active ? DateTime.UtcNow : null;
    }
    
    // config echo (no secrets)
    public string RegistrarHost => sip.Registrar;
    public string SipUsername => sip.Username;
    public int SipListenPort => sip.ListenPort;
    public string? PublicIp => string.IsNullOrWhiteSpace(sip.PublicIp) ? null : sip.PublicIp;
    public string DataDir => Path.GetFullPath(voicemail.DataDir);

    // greeting
    public string GreetingSource { get; init; } = greetingPath;

    // recording limits (VoicemailConfig)
    public int MaxRecordingSeconds => voicemail.MaxRecordingSeconds;
    public int MinRecordingSeconds => voicemail.MinRecordingSeconds;
    public int RecordingVolumePercent => voicemail.RecordingVolumePercent;
    public bool SaveVoicemailsWithoutRecording => voicemail.SaveVoicemailsWithoutRecording;
    public int AnswerAfterSeconds => voicemail.AnswerAfterSeconds;
    
    // ntfy notifications (NtfyConfig)
    public bool NtfyEnabled => ntfyService.IsEnabled;
    public string NtfyTopic => ntfyService.FullTopic;
    public string? PublicWebinterfaceUrl => ntfyService.PublicWebinterfaceUrl;
    
    // rate limits
    public bool RateLimitEnabled => rateLimit.Enabled;
    public int RateLimitTimeframeMinutes => rateLimit.TimeframeMinutes;
    public int RateLimitCallsPerTimeframe =>  rateLimit.CallsPerTimeframe;

    public bool AuthEnabled => AuthConfig.Enabled;
}
