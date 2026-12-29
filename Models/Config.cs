namespace PortableVoicemail.Models;

using System.ComponentModel.DataAnnotations;

/// <summary>SIP registration and transport settings.</summary>
public class SipConfig
{
    public const string ConfigKey = "Sip";

    [Required(ErrorMessage = "required")]
    public string Registrar { get; set; } = string.Empty;

    [Required(ErrorMessage = "required")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "required")]
    public string Password { get; set; } = string.Empty;

    [Range(60, 3600, ErrorMessage = "range")]
    public int RegistrationExpirySeconds { get; set; } = 300;

    [Range(1, 65535, ErrorMessage = "range")]
    public int ListenPort { get; set; } = 5060;

    // RTP data on this port, RTCP on port + 1
    [Range(1024, 65534, ErrorMessage = "range")]
    public int RtpPort { get; set; } = 40000;

    // Public IPv4 for NAT deployments. Empty -> auto-detect
    public string? PublicIp { get; set; }
}

public enum DefaultGreetingVoiceType
{
    Androgynous,
    Feminine,
    Masculine,
}

/// <summary>Voicemail recording and storage settings.</summary>
public class VoicemailConfig
{
    public const string ConfigKey = "Voicemail";

    public string DataDir { get; set; } = "./data";
    
    public string GreetingPath { get; set; } = "./data/greeting.wav";

    [EnumDataType(typeof(DefaultGreetingVoiceType), ErrorMessage = "invalid_value")]
    public DefaultGreetingVoiceType DefaultGreetingVoiceType { get; set; } = DefaultGreetingVoiceType.Androgynous;

    public string GreetingFallbackPath => this.DefaultGreetingVoiceType switch
    {
        DefaultGreetingVoiceType.Androgynous => "./voicemail-greeting-andro.wav",
        DefaultGreetingVoiceType.Feminine => "./voicemail-greeting-fem.wav",
        DefaultGreetingVoiceType.Masculine => "./voicemail-greeting-masc.wav",
    };

    public int AnswerAfterSeconds { get; set; } = 8;

    [Range(1, 600, ErrorMessage = "range")]
    public int MaxRecordingSeconds { get; set; } = 120;
    
    [Range(1, 30, ErrorMessage = "range")]
    public int MinRecordingSeconds { get; set; } = 2;

    [Range(10, 500, ErrorMessage = "range")]
    public int RecordingVolumePercent { get; set; } = 150;

    public bool SaveVoicemailsWithoutRecording { get; set; } = true;
}


/// <summary>
/// Push notification settings (https://ntfy.sh). An empty <see cref="TopicName"/> disables
/// notifications entirely, the rest of the app works without a configured ntfy server.
/// </summary>
public class NtfyConfig
{
    public const string ConfigKey = "Ntfy";
    
    public string Url { get; set; } = "https://ntfy.sh";

    public bool Enabled { get; set; } = false;
    
    [StringLength(30, MinimumLength = 1)]
    [RegularExpression("^[A-Za-z0-9_-]+$",
        ErrorMessage = "TopicName has to comply to ^[A-Za-z0-9_-]+$")]
    public string TopicName { get; set; } = "portable_voicemail";
    
    public string? Token { get; set; }
    
    public string? PublicWebinterfaceUrl { get; set; } = null;

    public string? GetNotificationClickUrl(Guid id)
    {
        if (PublicWebinterfaceUrl == null) return null;
        
        var baseUri = new Uri(this.PublicWebinterfaceUrl);
        var full = new Uri(baseUri, id.ToString());

        return full.ToString();
    }
}

/// <summary>
/// call rate limits to prevent people spaming the voicemail directly. has sensible defaults.
/// limit minimum has to be two and not less since people could call again because they want to leave a message.
/// </summary>
public class VoicemailRateLimitConfig
{
    public const string ConfigKey = "VoicemailRateLimiter";
    
    public bool Enabled { get; set; } = true;
    
    [Range(2, 10, ErrorMessage = "timeframe limit exceeded, limit exists to prevent ux fuckups")]
    public int TimeframeMinutes { get; set; } = 3;
    
    [Range(2, 20, ErrorMessage = "range exceeded, limit exists to prevent ux fuckups")]
    public int CallsPerTimeframe { get; set; } = 3;

    public int? LimitCallerDigits { get; set; } = null;
}

public class AuthConfig
{
    public const string ConfigKey = "Auth";
    public bool Enabled { get; set; } = false;
    public string? Password { get; set; }
}