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