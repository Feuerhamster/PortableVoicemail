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
    IStorageService storage,
    IStatusService statusService,
    INtfyService ntfy,
    ILoggerFactory loggerFactory,
    ILogger<VoicemailCallService> logger) : IVoicemailCallService
{
    private readonly SipConfig _sipConfig = sipConfig.Value;
    private readonly VoicemailConfig _voicemailConfig = voicemailConfig.Value;
    
    private readonly object _lock = new();
    private VoicemailCall? _activeCall;
    
    private readonly byte[] _greetingPcm = LoadGreeting(voicemailConfig.Value, logger);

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
            logger.LogInformation("Call from {Number}: cancelled before answer", caller.Number);
            return;
        }

        var draftResult = storage.CreateVoicemailDraft();
        if (draftResult.IsFailed)
        {
            logger.LogError("Call from {Number}: no storage available: {Details}", caller.Number, draftResult.FailureDetails);
            uas.Reject(SIPResponseStatusCodesEnum.ServiceUnavailable, "no storage available");
            return;
        }
        var draft = draftResult.Value!;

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
             result.Outcome == CallOutcome.Voicemail ? "PCMU/PCMA" : null);

         var savedResult = await storage.SaveVoicemail(metadata);
         
         if (savedResult.IsFailed)
         {
             logger.LogError("Call {CallId}: could not store message: {Details}", draft.Id, savedResult.FailureDetails);
             this.DeleteDraft(draft);
             return;
         }

         switch (result.Outcome)
         {
             case CallOutcome.Voicemail:
                 logger.LogInformation("Call {CallId}: stored voicemail {Id} ({Duration:F1}s)", draft.Id, draft.Id, result.RecordingDuration);
                 break;
             case CallOutcome.MissedCall:
                 this.DeleteRecordingFile(metadata.Id);
                 logger.LogInformation("Call {Id}: missed call logged ({Duration:F1}s)", draft.Id, result.RecordingDuration);
                 break;
             default:
                 this.DeleteDraft(draft);
                 logger.LogInformation("Call {CallId}: recording too short ({Duration:F1}s), discarded", draft.Id, result.RecordingDuration);
                 break;
         }
         
         //await NotifyAsync(metadata.Id);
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
    
    private void DeleteRecordingFile(Guid callId)
    {
        var deleteResult = storage.DeleteVoicemailAudioFile(callId);
        if (deleteResult.IsFailed)
        {
            logger.LogError("Call {CallId}: could not delete the recording after privacy abort: {Details}",
                callId, deleteResult.FailureDetails);
        }
    }

    private void DeleteDraft(VoicemailDraft draft)
    {
        var deleteResult = storage.DeleteVoicemailDraft(draft.Id);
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
}
