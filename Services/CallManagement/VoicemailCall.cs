using PortableVoicemail.Models;
using PortableVoicemail.Utils;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;
using SIPSorceryMedia.Abstractions;

namespace PortableVoicemail.Services.CallManagement;

public enum CallOutcome
{
    Voicemail,
    MissedCall,
    Discarded
}

public class CallResult
{
    public CallOutcome Outcome { get; private set; }
    public double RecordingDuration { get; private set; }
    
    public CallResult(double duration, bool privacyAborted, VoicemailConfig config)
    {
        this.RecordingDuration = duration;
        
        var isCompleteMessage = !privacyAborted && duration >= config.MinRecordingSeconds;

        if (isCompleteMessage)
        {
            this.Outcome = CallOutcome.Voicemail;
            return;
        }

        this.Outcome = config.LogMissedCalls ? CallOutcome.MissedCall : CallOutcome.Discarded;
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
    private readonly AudioRecorder _recorder = new(draft.AudioFilePath, config.MaxRecordingSeconds);
    private readonly CancellationTokenSource _recordingCt = new();

    private enum CallPhase
    {
        Initial,
        Intro,
        Recording,
        Stopped,
        PrivacyAbort,
        Finalized
    }

    private volatile CallPhase _phase = CallPhase.Initial;

    public async Task<CallResult> RunAsync()
    {
        CallResult result;
        
        try
        {
            var session = new MediaSessionHelper(rtpPort);
            session.OnAudioReceived += OnAudioReceived;
            _mediaSession = session;

            userAgent.OnCallHungup += this.OnHungUp;
            
            var answered = await userAgent.Answer(uas, session.Session);
            if (answered)
            {
                await session.Start();

                _phase = CallPhase.Intro;

                await session.PlayPcmAsync(greetingPcm);
                await session.PlayPcmAsync(ToneAudioHelper.PausePcm);
                await session.PlayPcmAsync(ToneAudioHelper.BeepPcm);
                await RecordAsync(_recordingCt.Token);
            }
            else
            {
                logger.LogWarning("Call {CallId}: answer was not accepted", draft.Id);
            }
        }
        catch (Exception e)
        {
            logger.LogWarning("Call {CallId}: {Message}", draft.Id, e.Message);
        }
        finally
        {
            var duration = _recorder.Stop();

            userAgent.OnCallHungup -= this.OnHungUp;
            
            if (_phase == CallPhase.PrivacyAbort)
            {
                IntentionallyAborted?.Invoke(draft.Id);
                await this.TryPlayAbortedConfirmationTones();
            }
            
            userAgent.Hangup();
            
            result = new CallResult(duration, _phase == CallPhase.PrivacyAbort, config);
            
            _phase = CallPhase.Finalized;
            
            
            _mediaSession?.Dispose();
        }

        return result;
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

        if (_phase is not (CallPhase.Recording or CallPhase.Stopped)) return;

        _phase = CallPhase.PrivacyAbort;
        logger.LogInformation("Call {CallId}: privacy abort triggered", draft.Id);
        _recordingCt.Cancel();
    }

    private async Task TryPlayAbortedConfirmationTones()
    {
        try
        {
            if (_mediaSession is { } session)
            {
                await session.PlayPcmAsync(ToneAudioHelper.PausePcm);
                await session.PlayPcmAsync(ToneAudioHelper.ConfirmationTonePcm);
            }
        }
        catch (Exception e)
        {
            // the caller may have hung up right after the keypress, the abort still completes
            logger.LogWarning("Call {CallId}: could not play the confirmation tone: {Message}", draft.Id, e.Message);
        }
    }

    private async Task RecordAsync(CancellationToken ct)
    {
        if (!userAgent.IsCallActive) return;
        
        _phase = CallPhase.Recording;
        _recorder.Start();
        
        try
        {
            await Task.Delay(config.MaxRecordingSeconds * 1000, ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        
        _phase = CallPhase.Stopped;
        logger.LogInformation("Call {CallId}: max recording duration reached", draft.Id);
    }
}
