using PortableVoicemail.Services;

namespace PortableVoicemail.Models;

/// <summary>Immutable snapshot of the answering machine's runtime state.</summary>
public record ServiceStatus(SipConfig sip, VoicemailConfig voicemail, INtfyService ntfyService)
{
    // registration
    public bool IsRegistered { get; private set; }
    public string? RegisteredAddress { get; private set; }
    public DateTimeOffset? LastRegistrationSuccess { get; private set; }
    public DateTimeOffset? NextRegistrationExpected { get; private set; }
    public string? LastError { get; private set; }

    public void SetRegistration(bool registered, string? address, string? lastError)
    {
        var now = DateTimeOffset.UtcNow;
        
        this.IsRegistered = registered;
        this.RegisteredAddress = address;
        this.LastError = lastError;
        this.LastRegistrationSuccess = registered ? now : this.LastRegistrationSuccess;
        this.NextRegistrationExpected = registered ? now.AddSeconds(sip.RegistrationExpirySeconds) : null;
    }

    // activity
    public bool CallActive { get; private set; }
    public CallerIdentity? ActiveCaller { get; private set; }
    public DateTimeOffset? CallStartedAt { get; private set; }
    
    public void SetCall(bool active, CallerIdentity? caller)
    {
        this.CallActive = active;
        this.ActiveCaller = caller;
        this.CallStartedAt = active ? DateTimeOffset.UtcNow : null;
    }
    
    // config echo (no secrets)
    public string RegistrarHost => sip.Registrar;
    public string SipUsername => sip.Username;
    public int SipListenPort => sip.ListenPort;
    public string? PublicIp => string.IsNullOrWhiteSpace(sip.PublicIp) ? null : sip.PublicIp;
    public string DataDir => Path.GetFullPath(voicemail.DataDir);

    // greeting
    public string GreetingSource { get; init; } = string.Empty;

    // recording limits (VoicemailConfig)
    public int MaxRecordingSeconds => voicemail.MaxRecordingSeconds;
    public int MinRecordingSeconds => voicemail.MinRecordingSeconds;
    public bool SaveVoicemailsWithoutRecording => voicemail.SaveVoicemailsWithoutRecording;

    // ntfy notifications (NtfyConfig)
    public bool NtfyEnabled => ntfyService.IsEnabled;
    public string NtfyTopic => ntfyService.FullTopic;
}
