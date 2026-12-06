using Microsoft.Extensions.Logging;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

using SignalGenerator = NAudio.Wave.SampleProviders.SignalGenerator;
using SignalGeneratorType = NAudio.Wave.SampleProviders.SignalGeneratorType;

namespace PortableVoicemail.Utils;

public static class ToneAudioHelper
{
    public const int SampleRate = 8000;
    public const int BytesPerSecond = SampleRate * 2; // 16-bit mono

    public static byte[] PausePcm { get; } = new byte[(int)(SampleRate * 0.4 * 2)];

    public static byte[] BeepPcm { get; } = GenerateTone(800, 0.3, 0.5);

    public static byte[] ConfirmationTonePcm { get; } = GenerateTone(600, 0.3, 0.7);

    /// <summary>
    /// Loads and verifies a wav audio file and returns raw pcm bytes
    /// </summary>
    public static Result<byte[]> LoadWavAudioFile(string path)
    {
        if (!File.Exists(path))
        {
            return Result<byte[]>.Failure( $"Audio file not found at {path}");
        }

        try
        {
            using var reader = new WaveFileReader(path);
            var format = reader.WaveFormat;

            if (format.SampleRate != SampleRate
                || format.BitsPerSample != 16
                || format.Channels != 1
                || format.Encoding != WaveFormatEncoding.Pcm)
            {
                return Result<byte[]>.Failure(
                    $"Audio file {path} has the wrong format: expected 8 kHz/16-bit/mono PCM, " +
                    $"found {format.SampleRate} Hz / {format.BitsPerSample}bit / {format.Channels} channel(s) / {format.Encoding}");
            }
            
            using var pcm = new MemoryStream();
            var buffer = new byte[BytesPerSecond];
            int read;
            while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                pcm.Write(buffer, 0, read);
            }
            
            return Result<byte[]>.Success(pcm.ToArray());
        }
        catch (Exception e)
        {
            return Result<byte[]>.Failure(e);
        }
    }

    /// <summary>Generates a sine tone via NAudios SignalGenerator, converted to 16-bit PCM by the library.</summary>
    private static byte[] GenerateTone(double frequency, double gain, double durationSeconds)
    {
        // SignalGenerator emits IEEE float samples; SampleToWaveProvider16 does the float→int16 conversion.
        var generator = new SignalGenerator(SampleRate, 1)
        {
            Type = SignalGeneratorType.Sin,
            Frequency = frequency,
            Gain = gain
        };

        var pcm16 = new SampleToWaveProvider16(generator);
        var buffer = new byte[(int)(SampleRate * durationSeconds) * 2];
        pcm16.Read(buffer);
        return buffer;
    }
}
