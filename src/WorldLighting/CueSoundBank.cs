using Raylib_cs;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Manages Raylib Sound loading (with AppContext.BaseDirectory fallback), playback, stopping, and unloading.
/// </summary>
internal sealed class CueSoundBank
{
    private const string AssetsFolder = "assets";
    private const string AudioSubfolder = "audio";

    private readonly Dictionary<SoundCue, Sound> _sounds = new();

    public void LoadAll()
    {
        foreach (var spec in SecurityCueSynth.CueSpecs)
        {
            string? assetPath = ResolveExistingPath(spec.FileName);
            Sound sound = assetPath is not null
                ? Raylib.LoadSound(assetPath)
                : WavBufferEncoder.CreateSound(spec.Fallback());
            Raylib.SetSoundVolume(sound, spec.Volume);
            _sounds[spec.Cue] = sound;
        }
    }

    public void Play(SoundCue cue, float pitch)
    {
        if (_sounds.TryGetValue(cue, out Sound sound) && Raylib.IsAudioDeviceReady())
        {
            Raylib.SetSoundPitch(sound, pitch);
            Raylib.PlaySound(sound);
        }
    }

    public void Stop(SoundCue cue)
    {
        if (_sounds.TryGetValue(cue, out Sound sound) && Raylib.IsAudioDeviceReady() && Raylib.IsSoundPlaying(sound))
        {
            Raylib.StopSound(sound);
        }
    }

    public bool IsPlaying(SoundCue cue) =>
        _sounds.TryGetValue(cue, out Sound sound) && Raylib.IsAudioDeviceReady() && Raylib.IsSoundPlaying(sound);

    public void StopAll()
    {
        if (!Raylib.IsAudioDeviceReady())
        {
            return;
        }

        foreach (Sound sound in _sounds.Values)
        {
            if (Raylib.IsSoundPlaying(sound))
            {
                Raylib.StopSound(sound);
            }
        }
    }

    public void UnloadAll()
    {
        if (Raylib.IsAudioDeviceReady())
        {
            foreach (Sound sound in _sounds.Values)
            {
                Raylib.UnloadSound(sound);
            }
        }

        _sounds.Clear();
    }

    internal static string? ResolveExistingPath(string fileName)
    {
        string relativePath = Path.Combine(AssetsFolder, AudioSubfolder, fileName);
        if (File.Exists(relativePath))
        {
            return relativePath;
        }

        string baseRelativePath = Path.Combine(AppContext.BaseDirectory, AssetsFolder, AudioSubfolder, fileName);
        return File.Exists(baseRelativePath) ? baseRelativePath : null;
    }
}
