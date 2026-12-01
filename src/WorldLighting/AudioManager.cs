using System.Text;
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
    private const float FootstepCooldownSeconds = 0.22f;
    private const float GlassCrunchCooldownSeconds = 0.18f;
    private const string BrokenGlassPrefix = "BrokenGlass:";

    private Sound? _footstepSound;
    private Sound? _glassCrunchSound;
    private Sound? _alarmSound;
    private Sound? _powerSwitchSound;
    private float _lastFootstepPlayedTime = -1f;
    private float _lastGlassPlayedTime = -1f;
    private bool _ownsAudioDevice;
    private bool _subscriptionProbeSeen;
    private bool _isDisposed;

    public bool IsInitialized { get; private set; }

    public void Initialize(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_isDisposed)
        {
            return;
        }

        _lastFootstepPlayedTime = -1f;
        _lastGlassPlayedTime = -1f;
        EnsureAudioLoaded();
        SubscribeIfNeeded(context);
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

    private void EnsureAudioLoaded()
    {
        if (IsInitialized || !Raylib.IsWindowReady())
        {
            return;
        }

        if (!Raylib.IsAudioDeviceReady())
        {
            Raylib.InitAudioDevice();
            _ownsAudioDevice = Raylib.IsAudioDeviceReady();
        }

        if (!Raylib.IsAudioDeviceReady())
        {
            return;
        }

        _footstepSound = CreateToneSound(NoiseCueFrequencyHz, ShortCueDurationSeconds);
        _glassCrunchSound = CreateToneSound(GlassCueFrequencyHz, GlassCueDurationSeconds);
        _alarmSound = CreateToneSound(AlarmCueFrequencyHz, AlarmCueDurationSeconds);
        _powerSwitchSound = CreateToneSound(PowerCueFrequencyHz, PowerCueDurationSeconds);
        IsInitialized = true;
    }

    private void SubscribeIfNeeded(GameContext context)
    {
        _subscriptionProbeSeen = false;
        context.EventBus.Publish(new AudioSubscriptionProbe());
        if (_subscriptionProbeSeen)
        {
            return;
        }

        context.EventBus.Subscribe<AudioSubscriptionProbe>(_ => _subscriptionProbeSeen = true);
        context.EventBus.Subscribe<NoiseEmittedEvent>(evt => OnNoiseEmitted(evt, context.ElapsedSeconds));
        context.EventBus.Subscribe<AlarmTriggeredEvent>(_ => PlaySoundIfActive(_alarmSound));
        context.EventBus.Subscribe<PowerStateChangedEvent>(_ => PlaySoundIfActive(_powerSwitchSound));
    }

    private void OnNoiseEmitted(NoiseEmittedEvent evt, float elapsedSeconds)
    {
        if (_isDisposed)
        {
            return;
        }

        bool isBrokenGlass = evt.SourceName.StartsWith(BrokenGlassPrefix, StringComparison.Ordinal);
        ref float lastTime = ref (isBrokenGlass ? ref _lastGlassPlayedTime : ref _lastFootstepPlayedTime);
        float cooldown = isBrokenGlass ? GlassCrunchCooldownSeconds : FootstepCooldownSeconds;
        if (elapsedSeconds - lastTime < cooldown)
        {
            return;
        }

        lastTime = elapsedSeconds;
        PlaySoundIfActive(isBrokenGlass ? _glassCrunchSound : _footstepSound);
    }

    private void PlaySoundIfActive(Sound? sound)
    {
        if (!_isDisposed && sound is Sound loaded && Raylib.IsAudioDeviceReady())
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
        Wave wave = Raylib.LoadWaveFromMemory(".wav", BuildSineWavBytes(frequencyHz, durationSeconds));
        Sound sound = Raylib.LoadSoundFromWave(wave);
        Raylib.UnloadWave(wave);
        return sound;
    }

    private static byte[] BuildSineWavBytes(float frequencyHz, float durationSeconds)
    {
        int sampleCount = Math.Max(1, (int)(SampleRateHz * durationSeconds));
        int dataBytes = sampleCount * BytesPerSample;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);

        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(WavRiffChunkBaseSize + dataBytes);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(FmtSubchunkSize);
        writer.Write(PcmAudioFormat);
        writer.Write(ChannelCount);
        writer.Write(SampleRateHz);
        writer.Write(SampleRateHz * ChannelCount * BytesPerSample);
        writer.Write((short)(ChannelCount * BytesPerSample));
        writer.Write(BitsPerSample);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataBytes);

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / SampleRateHz;
            float envelope = 1f - ((float)i / sampleCount);
            writer.Write((short)(MathF.Sin(TwoPi * frequencyHz * t) * envelope * MaxPcmAmplitude));
        }

        return stream.ToArray();
    }

    private readonly struct AudioSubscriptionProbe { }
}
