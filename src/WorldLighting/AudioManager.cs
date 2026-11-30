using System.Buffers.Binary;
using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Manages procedural stealth audio cues via GameEventBus and disposes Raylib audio resources before CloseWindow().
/// </summary>
public sealed class AudioManager : IDisposable
{
    private const int SampleRateHz = 22050;
    private const short BitsPerSample = 16;
    private const int BitsPerByte = 8;
    private const short ChannelCount = 1;
    private const int BytesPerSample = BitsPerSample / BitsPerByte;
    private const int WavHeaderBytes = 44;
    private const int WavRiffChunkBaseSize = 36;
    private const int FmtSubchunkSize = 16;
    private const short PcmAudioFormat = 1;
    private const float TwoPi = 2f * MathF.PI;
    private const float MaxPcmAmplitude = 12000f;
    private const float NoiseCueFrequencyHz = 260f;
    private const float GlassCueFrequencyHz = 980f;
    private const float AlarmCueFrequencyHz = 620f;
    private const float PowerCueFrequencyHz = 180f;
    private const float ShortCueDurationSeconds = 0.08f;
    private const float GlassCueDurationSeconds = 0.14f;
    private const float AlarmCueDurationSeconds = 0.28f;
    private const float PowerCueDurationSeconds = 0.18f;
    private const float NoisePlaybackCooldownSeconds = 0.22f;
    private const string BrokenGlassPrefix = "BrokenGlass:";

    private Sound? _footstepSound;
    private Sound? _glassCrunchSound;
    private Sound? _alarmSound;
    private Sound? _powerSwitchSound;
    private float _lastNoisePlayedTime = -1f;
    private bool _ownsAudioDevice;
    private bool _isDisposed;

    public bool IsInitialized { get; private set; }

    public void Initialize(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _lastNoisePlayedTime = -1f;

        if (!IsInitialized && Raylib.IsWindowReady())
        {
            if (!Raylib.IsAudioDeviceReady())
            {
                Raylib.InitAudioDevice();
                _ownsAudioDevice = Raylib.IsAudioDeviceReady();
            }

            if (Raylib.IsAudioDeviceReady())
            {
                _footstepSound = CreateToneSound(NoiseCueFrequencyHz, ShortCueDurationSeconds);
                _glassCrunchSound = CreateToneSound(GlassCueFrequencyHz, GlassCueDurationSeconds);
                _alarmSound = CreateToneSound(AlarmCueFrequencyHz, AlarmCueDurationSeconds);
                _powerSwitchSound = CreateToneSound(PowerCueFrequencyHz, PowerCueDurationSeconds);
                IsInitialized = true;
            }
        }

        context.EventBus.Subscribe<NoiseEmittedEvent>(evt => OnNoiseEmitted(evt, context.ElapsedSeconds));
        context.EventBus.Subscribe<AlarmTriggeredEvent>(_ => PlaySoundIfLoaded(_alarmSound));
        context.EventBus.Subscribe<PowerStateChangedEvent>(_ => PlaySoundIfLoaded(_powerSwitchSound));
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        UnloadSoundIfLoaded(ref _footstepSound);
        UnloadSoundIfLoaded(ref _glassCrunchSound);
        UnloadSoundIfLoaded(ref _alarmSound);
        UnloadSoundIfLoaded(ref _powerSwitchSound);

        if (_ownsAudioDevice && Raylib.IsAudioDeviceReady())
        {
            Raylib.CloseAudioDevice();
            _ownsAudioDevice = false;
        }

        IsInitialized = false;
    }

    private void OnNoiseEmitted(NoiseEmittedEvent evt, float elapsedSeconds)
    {
        if (elapsedSeconds - _lastNoisePlayedTime < NoisePlaybackCooldownSeconds)
        {
            return;
        }

        _lastNoisePlayedTime = elapsedSeconds;
        Sound? cue = evt.SourceName.StartsWith(BrokenGlassPrefix, StringComparison.Ordinal)
            ? _glassCrunchSound
            : _footstepSound;
        PlaySoundIfLoaded(cue);
    }

    private static void PlaySoundIfLoaded(Sound? sound)
    {
        if (sound is Sound loaded && Raylib.IsAudioDeviceReady())
        {
            Raylib.PlaySound(loaded);
        }
    }

    private static void UnloadSoundIfLoaded(ref Sound? sound)
    {
        if (sound is Sound loaded && Raylib.IsAudioDeviceReady())
        {
            Raylib.UnloadSound(loaded);
        }

        sound = null;
    }

    private static Sound CreateToneSound(float frequencyHz, float durationSeconds)
    {
        byte[] wavBytes = BuildSineWavBytes(frequencyHz, durationSeconds);
        Wave wave = Raylib.LoadWaveFromMemory(".wav", wavBytes);
        Sound sound = Raylib.LoadSoundFromWave(wave);
        Raylib.UnloadWave(wave);
        return sound;
    }

    private static byte[] BuildSineWavBytes(float frequencyHz, float durationSeconds)
    {
        int sampleCount = Math.Max(1, (int)(SampleRateHz * durationSeconds));
        int dataBytes = sampleCount * BytesPerSample;
        var buffer = new byte[WavHeaderBytes + dataBytes];

        WriteAscii(buffer, 0, "RIFF");
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4, 4), WavRiffChunkBaseSize + dataBytes);
        WriteAscii(buffer, 8, "WAVE");
        WriteAscii(buffer, 12, "fmt ");
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(16, 4), FmtSubchunkSize);
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(20, 2), PcmAudioFormat);
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(22, 2), ChannelCount);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(24, 4), SampleRateHz);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(28, 4), SampleRateHz * ChannelCount * BytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(32, 2), (short)(ChannelCount * BytesPerSample));
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(34, 2), BitsPerSample);
        WriteAscii(buffer, 36, "data");
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(40, 4), dataBytes);

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / SampleRateHz;
            float envelope = 1f - ((float)i / sampleCount);
            short sample = (short)(MathF.Sin(TwoPi * frequencyHz * t) * envelope * MaxPcmAmplitude);
            BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(WavHeaderBytes + (i * BytesPerSample), BytesPerSample), sample);
        }

        return buffer;
    }

    private static void WriteAscii(byte[] buffer, int offset, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            buffer[offset + i] = (byte)text[i];
        }
    }
}
