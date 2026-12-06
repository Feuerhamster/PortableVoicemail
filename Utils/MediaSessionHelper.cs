using System.Net;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;

namespace PortableVoicemail.Utils;

public class MediaSessionHelper : IDisposable
{
    private readonly VoIPMediaSession _session;
    
    public VoIPMediaSession Session => _session;
    
    public event Action<byte[], SDPWellKnownMediaFormatsEnum>? OnAudioReceived;
    
    public MediaSessionHelper(int rtpPort)
    {
        var audioSource = new AudioExtrasSource(
            new AudioEncoder(),
            new AudioSourceOptions { AudioSource = AudioSourcesEnum.None });
        audioSource.RestrictFormats(f => f.Codec is AudioCodecsEnum.PCMU or AudioCodecsEnum.PCMA);

        var session = new VoIPMediaSession(new VoIPMediaSessionConfig
        {
            MediaEndPoint = new MediaEndPoints { AudioSource = audioSource },
            BindPort = rtpPort
        });
        session.AcceptRtpFromAny = true;
        session.OnRtpPacketReceived += this.OnRtpReceived;
        this._session = session;
    }

    private void OnRtpReceived(IPEndPoint remoteEndPoint, SDPMediaTypesEnum mediaType, RTPPacket rtpPacket)
    {
        if (mediaType != SDPMediaTypesEnum.audio)
        {
            return;
        }

        var payloadType = (SDPWellKnownMediaFormatsEnum)rtpPacket.Header.PayloadType;
        
        this.OnAudioReceived?.Invoke(rtpPacket.Payload, payloadType);
    }

    public async Task Start()
    {
        await _session.Start();
        await _session.AudioExtrasSource.StartAudio();
    }
    
    /// <summary>
    /// Sends raw 8 kHz 16-bit mono PCM to the caller
    /// </summary>
    /// <param name="pcm">audio data</param>
    public async Task PlayPcmAsync(byte[] pcm)
    {
        await using var stream = new MemoryStream(pcm);
        await _session.AudioExtrasSource.SendAudioFromStream(stream, AudioSamplingRatesEnum.Rate8KHz);
    }

    public void Dispose()
    {
        _session.Dispose();
    }
}