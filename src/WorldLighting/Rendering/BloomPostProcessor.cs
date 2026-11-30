using System.Numerics;
using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Rendering3D;

namespace ShadowHeist.WorldLighting.Rendering;

/// <summary>
/// Renders additive GLSL bloom.fs light halos over lamps, keypads, and lasers and disposes GPU resources before CloseWindow().
/// </summary>
public sealed class BloomPostProcessor : IDisposable
{
    private const string BloomShaderPath = "assets/shaders/bloom.fs";
    private const int GlowTextureSize = 64;
    private const float GlowRadialDensity = 0.25f;
    private const float HalfScale = 0.5f;
    private const float LampElevationY = 36f;
    private const float KeypadElevationY = 36f;
    private const float LaserElevationY = 30f;
    private const float LampHaloSize = 110f;
    private const float KeypadHaloSize = 72f;
    private const float LaserHaloSize = 54f;
    private const float MinBeamDistanceSquared = 1f;
    private const int LaserMidpointSamples = 3;

    private static readonly Color WarmLampBloomColor = new(255, 220, 140, 42);
    private static readonly Color KeypadNormalBloomColor = new(74, 222, 128, 48);
    private static readonly Color KeypadAlarmBloomColor = new(244, 63, 94, 58);
    private static readonly Color LaserBloomColor = new(244, 63, 94, 46);

    private Shader _bloomShader;
    private Texture2D _glowTexture;
    private bool _isLoaded;
    private bool _isDisposed;

    public bool IsActive => _isLoaded && !_isDisposed;

    public void DrawBloomOverlay(
        GameContext context,
        IReadOnlyList<LaserTripwire> lasers,
        IReadOnlyList<Vector2> keypadPositions,
        bool isPenthouse)
    {
        if (_isDisposed || !Raylib.IsWindowReady())
        {
            return;
        }

        EnsureInitialized();
        if (!_isLoaded)
        {
            return;
        }

        Camera3D camera = context.Camera.Camera;
        Raylib.BeginBlendMode(BlendMode.Additive);
        Raylib.BeginShaderMode(_bloomShader);

        if (context.AreLobbyLightsPowered)
        {
            DrawLampHalos(camera, isPenthouse);
        }

        DrawKeypadHalos(camera, keypadPositions, context.IsAlarmTriggered);
        DrawLaserHalos(camera, lasers);

        Raylib.EndShaderMode();
        Raylib.EndBlendMode();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (!_isLoaded || !Raylib.IsWindowReady())
        {
            return;
        }

        Raylib.UnloadTexture(_glowTexture);
        Raylib.UnloadShader(_bloomShader);
        _isLoaded = false;
    }

    private void DrawLampHalos(Camera3D camera, bool isPenthouse)
    {
        foreach (FurnitureSpec spec in BankFurnitureLayout.GetLayoutForLevel(isPenthouse))
        {
            if (!spec.EmitsWarmGlow)
            {
                continue;
            }

            Vector2 screenPos = Raylib.GetWorldToScreen(new Vector3(spec.Position.X, LampElevationY, spec.Position.Y), camera);
            DrawGlowSprite(screenPos, LampHaloSize, WarmLampBloomColor);
        }
    }

    private void DrawKeypadHalos(Camera3D camera, IReadOnlyList<Vector2> keypadPositions, bool isAlarm)
    {
        Color glowColor = isAlarm ? KeypadAlarmBloomColor : KeypadNormalBloomColor;
        foreach (Vector2 pos in keypadPositions)
        {
            Vector2 screenPos = Raylib.GetWorldToScreen(new Vector3(pos.X, KeypadElevationY, pos.Y), camera);
            DrawGlowSprite(screenPos, KeypadHaloSize, glowColor);
        }
    }

    private void DrawLaserHalos(Camera3D camera, IReadOnlyList<LaserTripwire> lasers)
    {
        foreach (LaserTripwire laser in lasers)
        {
            if (!laser.IsActive || Vector2.DistanceSquared(laser.Origin, laser.BeamEnd) <= MinBeamDistanceSquared)
            {
                continue;
            }

            for (int i = 0; i <= LaserMidpointSamples; i++)
            {
                float t = (float)i / LaserMidpointSamples;
                Vector2 sample2D = Vector2.Lerp(laser.Origin, laser.BeamEnd, t);
                Vector2 screenPos = Raylib.GetWorldToScreen(new Vector3(sample2D.X, LaserElevationY, sample2D.Y), camera);
                DrawGlowSprite(screenPos, LaserHaloSize, LaserBloomColor);
            }
        }
    }

    private void DrawGlowSprite(Vector2 screenCenter, float size, Color tint)
    {
        var source = new Rectangle(0f, 0f, _glowTexture.Width, _glowTexture.Height);
        var dest = new Rectangle(screenCenter.X - (size * HalfScale), screenCenter.Y - (size * HalfScale), size, size);
        Raylib.DrawTexturePro(_glowTexture, source, dest, Vector2.Zero, 0f, tint);
    }

    private void EnsureInitialized()
    {
        if (_isLoaded || !File.Exists(BloomShaderPath))
        {
            return;
        }

        _bloomShader = Raylib.LoadShader(null, BloomShaderPath);
        Image radialImage = Raylib.GenImageGradientRadial(GlowTextureSize, GlowTextureSize, GlowRadialDensity, Color.White, Color.Blank);
        _glowTexture = Raylib.LoadTextureFromImage(radialImage);
        Raylib.UnloadImage(radialImage);
        _isLoaded = _bloomShader.Id > 0 && _glowTexture.Id > 0;
    }
}
