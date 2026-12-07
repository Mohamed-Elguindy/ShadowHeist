using ShadowHeist.Core.Events;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Routes NoiseEmittedEvent sources onto SoundCues with per-source cooldowns and L/R footstep gait pitch alternation.
/// </summary>
internal sealed class NoiseAudioRouter
{
    private const float FootstepCooldownSeconds = 0.20f;
    private const float GlassCrunchCooldownSeconds = 0.44f;
    private const float GlassStepSuppressionSeconds = 0.16f;
    private const float NeutralPitch = 1.0f;
    private const float LeftStepBasePitch = 0.94f;
    private const float RightStepBasePitch = 1.03f;
    private const float StepPitchJitter = 0.04f;
    private const float HalfSpanOffset = 0.5f;
    private const string BrokenGlassPrefix = "BrokenGlass:";
    private const string CoinGadgetSource = "Gadget:Coin";
    private const string PlayerFootstepPrefix = "PlayerFootstep:";
    private const string SprintStepToken = "Sprint";
    private const string LootCratePrefix = "LootCrate:";

    private readonly Random _pitchRandom = new();
    private float _lastFootstepPlayedTime = -1f;
    private float _lastGlassPlayedTime = -1f;
    private bool _isLeftStep = true;

    public bool IsNextStepLeft => _isLeftStep;

    public void Reset()
    {
        _lastFootstepPlayedTime = -1f;
        _lastGlassPlayedTime = -1f;
        _isLeftStep = true;
    }

    public void Route(NoiseEmittedEvent evt, float elapsedSeconds, Action<SoundCue, float> playCue)
    {
        if (TryRouteImmediate(evt.SourceName, playCue))
        {
            return;
        }

        if (evt.SourceName.StartsWith(BrokenGlassPrefix, StringComparison.Ordinal))
        {
            HandleGlass(elapsedSeconds, playCue);
            return;
        }

        if (evt.SourceName.StartsWith(PlayerFootstepPrefix, StringComparison.Ordinal))
        {
            HandleFootstep(evt.SourceName, elapsedSeconds, playCue);
        }
    }

    private static bool TryRouteImmediate(string sourceName, Action<SoundCue, float> playCue)
    {
        if (sourceName.StartsWith(LootCratePrefix, StringComparison.Ordinal))
        {
            playCue(SoundCue.LootPickup, NeutralPitch);
            return true;
        }

        if (string.Equals(sourceName, CoinGadgetSource, StringComparison.Ordinal))
        {
            playCue(SoundCue.CoinToss, NeutralPitch);
            return true;
        }

        return false;
    }

    private void HandleGlass(float elapsedSeconds, Action<SoundCue, float> playCue)
    {
        if (elapsedSeconds - _lastGlassPlayedTime < GlassCrunchCooldownSeconds)
        {
            return;
        }

        _lastGlassPlayedTime = elapsedSeconds;
        playCue(SoundCue.GlassCrunch, NeutralPitch);
    }

    private void HandleFootstep(string sourceName, float elapsedSeconds, Action<SoundCue, float> playCue)
    {
        if (elapsedSeconds - _lastGlassPlayedTime < GlassStepSuppressionSeconds ||
            elapsedSeconds - _lastFootstepPlayedTime < FootstepCooldownSeconds)
        {
            return;
        }

        _lastFootstepPlayedTime = elapsedSeconds;
        SoundCue cue = sourceName.Contains(SprintStepToken, StringComparison.OrdinalIgnoreCase)
            ? SoundCue.SprintStep
            : SoundCue.WalkStep;
        float basePitch = _isLeftStep ? LeftStepBasePitch : RightStepBasePitch;
        _isLeftStep = !_isLeftStep;
        playCue(cue, basePitch + ((float)_pitchRandom.NextDouble() - HalfSpanOffset) * StepPitchJitter);
    }
}
