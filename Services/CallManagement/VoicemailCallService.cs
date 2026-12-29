using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using PortableVoicemail.Utils;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;

namespace PortableVoicemail.Services.CallManagement;

public interface IVoicemailCallService
{
   Task HandleIncomingCallAsync(SIPUserAgent userAgent, SIPRequest invite);

    void HangupActiveCall();

    void HandleDtmfTone(byte tone);
}

/// <summary>
/// Handles a sip call as a voicemail
/// </summary>
public class VoicemailCallService(
    IOptions<SipConfig> sipConfig,
    IOptions<VoicemailConfig> voicemailConfig,
    IOptions<VoicemailRateLimitConfig> voicemailRateLimitConfig,
    IStorageService storage,
    IStatusService statusService,
    INtfyService ntfy,
    ILoggerFactory loggerFactory,
    ILogger<VoicemailCallService> logger) : IVoicemailCallService
{
    private readonly SipConfig _sipConfig = sipConfig.Value;
    private readonly VoicemailConfig _voicemailConfig = voicemailConfig.Value;

    private readonly CustomRateLimiter? _rateLimiter = CreateCustomRateLimiter(voicemailRateLimitConfig.Value);
    
    private readonly object _lock = new();
    private VoicemailCall? _activeCall;
    
    private readonly byte[] _greetingPcm = LoadGreeting(voicemailConfig.Value, logger);

    private static CustomRateLimiter? CreateCustomRateLimiter(VoicemailRateLimitConfig config)
    {
        if (!config.Enabled) return null;
        
        return new CustomRateLimiter(config.TimeframeMinutes, config.CallsPerTimeframe);
    }
    
    private static byte[] LoadGreeting(VoicemailConfig config, ILogger logger)
    {
        var greetingPath = File.Exists(config.GreetingPath) ? config.GreetingPath : config.GreetingFallbackPath;
        
        var loadResult = ToneAudioHelper.LoadWavAudioFile(greetingPath);

        if (loadResult.IsFailed)
        {
            throw new InvalidOperationException(
                $"Cannot load the greeting: {loadResult.FailureDetails}");
        }
        
        logger.LogInformation("Greeting loaded: {Greeting}", greetingPath);

        return loadResult.Value!;
    }

    public async Task HandleIncomingCallAsync(SIPUserAgent userAgent, SIPRequest invite)
    {
        var uas = userAgent.AcceptCall(invite);

        var caller = invite.GetCallerIdentity();
        if (uas.IsCancelled)
        {
            logger.LogInformation("Call from {Handle}: cancelled before answer", caller.Handle);
            return;
        }
        
        logger.LogInformation("Accepted call from {Handle}", caller.Handle);
        
        var isRateLimited = this.HandleRateLimit(caller);

        if (isRateLimited)
        {
            uas.Reject(SIPResponseStatusCodesEnum.BusyHere, "rate limit exceeded");
            logger.LogInformation("Call from {Handle}: cancelled due to rate limit", caller.Handle);
            return;
        }

        var draftResult = storage.CreateVoicemailDraft();
        if (draftResult.IsFailed)
        {
            logger.LogError("Call from {Handle}: no storage available: {Details}", caller.Handle, draftResult.FailureDetails);
            uas.Reject(SIPResponseStatusCodesEnum.ServiceUnavailable, "no storage available");
            return;
        }
        var draft = draftResult.Value!;
        
        logger.LogInformation("Call from {Handle} is handled as {CallId}", caller.Handle, draft.Id);

        var call = new VoicemailCall(
            userAgent, uas, draft, _greetingPcm, _voicemailConfig, _sipConfig.RtpPort,
            loggerFactory.CreateLogger<VoicemailCall>());
        
        call.IntentionallyAborted += DeleteRecordingFile;

        var timestamp = DateTime.UtcNow;

        lock (_lock)
        {
            _activeCall = call;
        }

        statusService.SetCall(true, caller);

        var result = await call.RunAsync();
        
         ReleaseActiveCall(_activeCall!);
         
         var metadata = new StoredVoicemailMetadata(
             draft.Id,
             caller,
             timestamp,
             invite.Header.CallId, 
             result.OutcomeAction == CallOutcomeAction.SaveVoicemail ? "PCMU/PCMA" : null);

         var savedResult = await storage.SaveVoicemail(metadata);
         
         if (savedResult.IsFailed)
         {
             logger.LogError("Call {CallId}: could not store message: {Details}", draft.Id, savedResult.FailureDetails);
             this.DeleteVoicemailDirectory(draft);
             return;
         }

         if (result.RecordingDuration > 0 && result.RecordingDurationBelowMinimum)
         {
             logger.LogInformation("Call {Id}: recording duration is below minimum ({Duration:F1}s)", draft.Id, result.RecordingDuration);
         }

         switch (result.OutcomeAction)
         {
             case CallOutcomeAction.SaveVoicemail:
                 logger.LogInformation("Call {CallId}: stored voicemail {Id} ({Duration:F1}s), operation completed", draft.Id, draft.Id, result.RecordingDuration);
                 await NotifyAsync(metadata.Id);
                 break;
             case CallOutcomeAction.SaveBlankVoicemail:
                 this.DeleteRecordingFile(metadata.Id);
                 await NotifyAsync(metadata.Id);
                 logger.LogInformation("Call {Id}: stored as missed call, operation completed", draft.Id);
                 break;
             default:
                 this.DeleteVoicemailDirectory(draft);
                 logger.LogInformation("Call {CallId}: discarded voicemail, operation completed", draft.Id);
                 break;
         }
    }

    public void HangupActiveCall()
    {
        lock (_lock)
        {
            _activeCall?.Hangup();
        }
    }
    
    /// <summary>
    /// ntfy push
    /// </summary>
    private async Task NotifyAsync(Guid voicemailId)
    {
        try
        {
            var metadataResult = await storage.GetVoicemail(voicemailId);
            if (metadataResult.IsFailed)
            {
                logger.LogWarning("Could not load message {Id} for the ntfy notification: {Details}",
                    voicemailId, metadataResult.FailureDetails);
                return;
            }

            var result = await ntfy.SendNotification(metadataResult.Value!);
            if (result.IsFailed)
            {
                logger.LogWarning("Could not send ntfy notification for message {Id}: {Details}",
                    voicemailId, result.FailureDetails);
            }
        }
        catch (Exception e)
        {
            logger.LogWarning("Could not send ntfy notification for message {Id}: {Message}",
                voicemailId, e.Message);
        }
    }
    
    /// <summary>
    /// Deletes a reording file for a call. can also be executed if there is no file, will just return nothing.
    /// </summary>
    /// <param name="callId"></param>
    private void DeleteRecordingFile(Guid callId)
    {
        var deleteResult = storage.DeleteVoicemailAudioFile(callId);
        if (deleteResult.IsFailed)
        {
            if (deleteResult.FailureType == EFailureType.Unexpected)
            {
                logger.LogError("Call {CallId}: could not delete recording: {Details}",
                    callId, deleteResult.FailureDetails);
            }

            return;
        }
        
        logger.LogInformation("Call {Id}: audio recording file deleted", callId);
    }

    private void DeleteVoicemailDirectory(VoicemailDraft draft)
    {
        var deleteResult = storage.DeleteVoicemailDirectory(draft.Id);
        if (deleteResult.IsFailed)
        {
            logger.LogWarning("Could not delete draft folder of call {CallId}: {Details}",
                draft.Id, deleteResult.FailureDetails);
        }
    }
    
    public void HandleDtmfTone(byte tone)
    {
        VoicemailCall? call;
        lock (_lock)
        {
            call = _activeCall;
        }

        call?.OnDtmfTone(tone);
    }

    private void ReleaseActiveCall(VoicemailCall finished)
    {
        lock (_lock)
        {
            if (!ReferenceEquals(_activeCall, finished))
            {
                return;
            }

            _activeCall = null;
        }

        statusService.SetCall(false, null);
    }

    private bool HandleRateLimit(CallerIdentity caller)
    {
        if (_rateLimiter == null) return false;

        if (voicemailRateLimitConfig.Value?.LimitCallerDigits != null)
        {
            if (caller.Number == null || caller.Number.Length > voicemailRateLimitConfig.Value.LimitCallerDigits)
            {
                return true;
            }
        }

        return !_rateLimiter.TryAcquire(caller.IdentityHash);
    }
}
