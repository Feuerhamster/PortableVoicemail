using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;

namespace PortableVoicemail.Services;

public interface IStatusService
{
    /// <summary>Called by the SIP service whenever the registration state changes.</summary>
    void SetRegistration(bool registered, string? aor, string? lastError);

    /// <summary>Called by the call service while a call is being handled.</summary>
    void SetCall(bool active, CallerIdentity? caller);

    /// <summary>Snapshot enriched with message counts, last activity and recording limits — used by the status page.</summary>
    ServiceStatus GetStatus();
}

/// <summary>Thread-safe status holder — updated by SIP/call/greeting services, read by the UI.</summary>
public class StatusService(
    IStorageService storage,
    IOptions<SipConfig> sipConfig,
    IOptions<VoicemailConfig> voicemailConfig,
    IOptions<AuthConfig>  authConfig,
    INtfyService ntfyService,
    ILogger<StatusService> logger,
    IOptions<VoicemailRateLimitConfig> voicemailRateLimitConfig,
    IMemoryCache cache) : IStatusService
{
    private readonly object _lock = new();
    
    private const string CacheKey = "VoicemailStatus";

    public void SetRegistration(bool registered, string? address, string? lastError)
    {
        lock (_lock)
        {
            var status = this.GetStatus();
            status.SetRegistration(registered, address, lastError);
            cache.Set(CacheKey, status);
        }
    }

    public void SetCall(bool active, CallerIdentity? caller)
    {
        lock (_lock)
        {
            var status = this.GetStatus();
            status.SetCall(active, caller);
            cache.Set(CacheKey, status);
        }
    }
    
    /// <inheritdoc />
    public ServiceStatus GetStatus()
    {
        if (cache.TryGetValue<ServiceStatus>(CacheKey, out var cachedStatus))
        {
            return cachedStatus;
        }
        
        var greetingPath = File.Exists(voicemailConfig.Value.GreetingPath) ? voicemailConfig.Value.GreetingPath : voicemailConfig.Value.GreetingFallbackPath;
        
        var status = new ServiceStatus(
            sipConfig.Value,
            voicemailConfig.Value,
            voicemailRateLimitConfig.Value,
            authConfig.Value,
            ntfyService,
            greetingPath);

        cache.Set(CacheKey, status);
        return status;
    }
}
