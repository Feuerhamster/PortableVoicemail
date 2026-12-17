using PortableVoicemail.Models;
using PortableVoicemail.Utils;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;
using SIPSorceryMedia.Abstractions;

namespace PortableVoicemail.Services.CallManagement;

public enum CallOutcomeAction
{
    SaveVoicemail,
    SaveBlankVoicemail,
    Discard
}

public enum CallPhase
{
    Initial,
    Intro,
    Recording,
    Stopped,
    Finalized
}

public class CallResult
{
    public CallOutcomeAction OutcomeAction { get; private set; }
    public double? RecordingDuration { get; private set; }
    
    public bool RecordingDurationBelowMinimum { get; private set; }
    
    public bool HadPrivacyAbort { get; private set; }
    
    
    public CallResult(double? duration, CallPhase phase, bool privacyAbort, VoicemailConfig config)
    {
        this.RecordingDuration = duration;
        this.RecordingDurationBelowMinimum = duration < config.MinRecordingSeconds;
        this.HadPrivacyAbort = privacyAbort;

        // voicemail didnt even started
        if (phase == CallPhase.Initial)
        {
            this.OutcomeAction = CallOutcomeAction.Discard;
            return;
        }
        
        // happy case: voicemail recorded and want to save
        if (phase == CallPhase.Finalized && !this.RecordingDurationBelowMinimum && !privacyAbort)
        {
            this.OutcomeAction = CallOutcomeAction.SaveVoicemail;
            return;
        }
        
        // everything else
        this.OutcomeAction = config.SaveVoicemailsWithoutRecording ? CallOutcomeAction.SaveBlankVoicemail : CallOutcomeAction.Discard;
    }
}

/// <summary>
/// Answering machine business logic for a single call
/// </summary>
internal class VoicemailCall(
    SIPUserAgent userAgent,
    SIPServerUserAgent uas,
    VoicemailDraft draft,
    byte[] greetingPcm,
    VoicemailConfig config,
    int rtpPort,
    ILogger<VoicemailCall> logger)
{
    public event Action<Guid>? IntentionallyAborted;
    
    private MediaSessionHelper? _mediaSession;
    private readonly AudioRecorder _recorder = new(draft.AudioFilePath, config.MaxRecordingSeconds, config.RecordingVolumePercent);
    private readonly CancellationTokenSource _recordingCt = new();
    
    private bool _privacyAbortTriggered = false;

    private volatile CallPhase _phase = CallPhase.Initial;

    public async Task<CallResult> RunAsync()
    {
        // answering machine waiting
        var isCanceled = await this.WaitForVoicemailAnsweringTimeout();

        if (isCanceled)
        {
            return new CallResult(0, _phase, _privacyAbortTriggered, config);
        }
        
        // init media session & call
        var session = new MediaSessionHelper(rtpPort);
        session.OnAudioReceived += OnAudioReceived;
        _mediaSession = session;

        userAgent.OnCallHungup += this.OnHungUp;
        
        bool answered;
        try
        {
            answered = await userAgent.Answer(uas, session.Session);
        }
        catch (Exception e)
        {
            // caller cancelled while we were answering etc.
            logger.LogWarning("Call {CallId}: answer failed: {Message}", draft.Id, e.Message);
            answered = false;
        }

        if (!answered)
        {
            // something went wrong, shouldnt happen in regular flow
            logger.LogWarning("Call {CallId}: answer was not accepted", draft.Id);
            
            _mediaSession?.Dispose();
            userAgent.OnCallHungup -= this.OnHungUp;
            
            return new CallResult(0, _phase, _privacyAbortTriggered, config);
        }
        

        logger.LogInformation("Call {CallId}: answered, running voicemail routine...", draft.Id);

        double duration = 0;
        
        try
        {
            await session.Start();

            _phase = CallPhase.Intro;

            await session.PlayPcmAsync(greetingPcm);
            await session.PlayPcmAsync(ToneAudioHelper.PausePcm);
            await session.PlayPcmAsync(ToneAudioHelper.BeepPcm);
            
            duration = await RecordAsync(_recordingCt.Token);
        }
        catch(Exception e)
        {
            // shouldnt happen, but better safe then sorry
            logger.LogError("Call {CallId}: {Message}", draft.Id, e.Message);
        }

        
        // voicemail loop done, cleanup and finish
        
        userAgent.OnCallHungup -= this.OnHungUp;
            
        if (_privacyAbortTriggered)
        {
            IntentionallyAborted?.Invoke(draft.Id);
            await this.TryPlayAbortedConfirmationTones();
        }
            
        userAgent.Hangup();
        _mediaSession?.Dispose();
        
        logger.LogInformation("Call {Id}: hungup", draft.Id);
        
        _phase = CallPhase.Finalized;
        
        var result = new CallResult(duration, _phase, _privacyAbortTriggered, config);
        
        return result; 
    }

    /// <summary>
    /// timeout before answering the call (to give user time to pick up phone themselves)
    /// </summary>
    /// <returns>bool indicating if call has been canceled</returns>
    private async Task<bool> WaitForVoicemailAnsweringTimeout()
    {
        if (config.AnswerAfterSeconds < 1) return false;
        
        logger.LogInformation("Call {CallId}: waiting for answering timeout...", draft.Id);
        
        var callTimeoutToken = new CancellationTokenSource();

        void CancelExecution(ISIPServerUserAgent agent, SIPRequest request)
        {
            callTimeoutToken.Cancel();
        }

        uas.CallCancelled += CancelExecution;
        
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(config.AnswerAfterSeconds), callTimeoutToken.Token);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Call {Id}: canceled from server", draft.Id);
        }
        finally
        {
            uas.CallCancelled -= CancelExecution;
        }

        return callTimeoutToken.IsCancellationRequested;
    }

    public void OnAudioReceived(byte[] audioData, SDPWellKnownMediaFormatsEnum format)
    {
        if (_phase != CallPhase.Recording)
        {
            return;
        }

        var limitReached = _recorder.WriteAudioData(audioData, format);

        if (!limitReached) return;
    }

    public void Hangup() => userAgent.Hangup();

    public SIPDialogue? Dialogue => userAgent.Dialogue;

    public void OnHungUp(SIPDialogue dialogue)
    {
        this._recordingCt.Cancel();
    }
    
    /// <summary>
    /// Privacy abort
    /// </summary>
    /// <param name="tone"></param>
    public void OnDtmfTone(byte tone)
    {
        if (tone != 0) return;

        if (_phase is not CallPhase.Recording) return;
        
        logger.LogInformation("Call {CallId}: privacy abort triggered", draft.Id);
        _privacyAbortTriggered = true;
        _recordingCt.Cancel();
    }

    private async Task TryPlayAbortedConfirmationTones()
    {
        if (_mediaSession == null) return;
        
        try
        {
            await _mediaSession.PlayPcmAsync(ToneAudioHelper.PausePcm);
            await _mediaSession.PlayPcmAsync(ToneAudioHelper.ConfirmationTonePcm);
        }
        catch (Exception e)
        {
            // the caller may have hung up right after the keypress, the abort still completes
            logger.LogWarning("Call {CallId}: could not play the confirmation tone: {Message}", draft.Id, e.Message);
        }
    }

    private async Task<double> RecordAsync(CancellationToken ct)
    {
        if (!userAgent.IsCallActive) return 0;
        
        _phase = CallPhase.Recording;
        _recorder.Start();
        
        logger.LogInformation("Call {CallId}: stated voicemessage recording...", draft.Id);
        
        try
        {
            await Task.Delay(config.MaxRecordingSeconds * 1000, ct);
        }
        catch (OperationCanceledException)
        {
        }
        
        var duration = _recorder.Stop();
        _phase = CallPhase.Stopped;

        return duration;
    }
}
