using NAudio.Wave;
using SIPSorcery.Media;
using SIPSorceryMedia.Abstractions;

namespace PortableVoicemail.Utils;

/// <summary>
/// Thread safe wave audio recorder
/// </summary>
public sealed class AudioRecorder(string wavFilePath, int maxRecordingSeconds, int recordingVolumePercent)
{
    private readonly object _writeLock = new();
    private readonly double _gain = recordingVolumePercent / 100.0;

    private WaveFileWriter? _wavWriter;
    private long _bytesWritten;
    private bool _stopped;

    /// <summary>
    /// Creates the wave file to record to, so the recorder can start and do its work
    /// </summary>
    public void Start()
    {
        lock (_writeLock)
        {
            if (_stopped)
            {
                return;
            }

            _wavWriter ??= new WaveFileWriter(wavFilePath, new WaveFormat(ToneAudioHelper.SampleRate, 16, 1));
        }
    }

    /// <summary>
    /// Write data to the audio recorder
    /// </summary>
    /// <param name="data">binary audio data</param>
    /// <param name="mediaFormat">audio format</param>
    /// <returns>bool indicating if the recording limit is reached</returns>
    public bool WriteAudioData(byte[] data, SDPWellKnownMediaFormatsEnum mediaFormat)
    {
        var samples = new short[data.Length];
        for (var i = 0; i < data.Length; i++)
        {
            samples[i] = mediaFormat == SDPWellKnownMediaFormatsEnum.PCMA
                ? ALawDecoder.ALawToLinearSample(data[i])
                : MuLawDecoder.MuLawToLinearSample(data[i]);

            if (_gain != 1.0)
            {
                samples[i] = (short)Math.Clamp(samples[i] * _gain, short.MinValue, short.MaxValue);
            }
        }

        lock (_writeLock)
        {
            if (_stopped)
            {
                return false;
            }

            // not started yet
            if (_wavWriter is null)
            {
                return false;
            }

            _wavWriter.WriteSamples(samples, 0, samples.Length);
            _bytesWritten += samples.Length * 2;

            return _bytesWritten >= (long)maxRecordingSeconds * ToneAudioHelper.BytesPerSecond;
        }
    }

    private double RecordedDuration => _bytesWritten / (double)ToneAudioHelper.BytesPerSecond;
    
    /// <summary>
    /// Closes and finalizes the recording
    /// </summary>
    /// <returns>recording duration in seconds</returns>
    public double Stop()
    {
        lock (_writeLock)
        {
            if (_stopped)
            {
                return this.RecordedDuration;
            }

            _stopped = true;
            _wavWriter?.Dispose();
            _wavWriter = null;
            return this.RecordedDuration;
        }
    }
}
