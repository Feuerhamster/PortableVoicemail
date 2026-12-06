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

    // Must be even: RTP data on this port, RTCP on port + 1.
    [Range(1024, 65534, ErrorMessage = "range")]
    public int RtpPort { get; set; } = 40000;

    // Public IPv4 for NAT deployments. Empty → auto-detect.
    public string? PublicIp { get; set; }
}

/// <summary>Voicemail recording and storage settings.</summary>
public class VoicemailConfig
{
    public const string ConfigKey = "Voicemail";

    public string DataDir { get; set; } = "./data";

    // First existing path wins: the data dir volume takes precedence, the repo copy is the fallback.
    // Any uncompressed PCM WAV; converted to 8 kHz raw PCM at startup.
    public string GreetingPath { get; set; } = "./data/greeting.wav";
    
    public string GreetingFallbackPath { get; set; } = "greeting.wav";

    [Range(1, 3600, ErrorMessage = "range")]
    public int MaxRecordingSeconds { get; set; } = 120;
    
    [Range(0, 60, ErrorMessage = "range")]
    public int MinRecordingSeconds { get; set; } = 2;

    public bool LogMissedCalls { get; set; } = true;
}


/// <summary>
/// Push notification settings (https://ntfy.sh). An empty <see cref="TopicName"/> disables
/// notifications entirely — the rest of the app works without a configured ntfy server.
/// </summary>
public class NtfyConfig
{
    public const string ConfigKey = "Ntfy";
    
    public string Url { get; set; } = "https://ntfy.sh";
    
    public bool Enabled { get; set; }
    
    [StringLength(31, MinimumLength = 1)]
    [RegularExpression("^[A-Za-z0-9_-]+$",
        ErrorMessage = "TopicName has to comply to ^[A-Za-z0-9_-]+$")]
    public string TopicName { get; set; } = "portable_voicemail";
    
    public string? Token { get; set; }
    
    public string Language { get; set; } = "en";
}

