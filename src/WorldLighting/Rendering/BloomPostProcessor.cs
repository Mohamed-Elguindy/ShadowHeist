using System.Numerics;
using Raylib_cs;
using ShadowHeist.Core;

namespace ShadowHeist.WorldLighting.Rendering;

/// <summary>
/// Renders emissive halos into a fullscreen buffer processed through assets/shaders/bloom.fs and disposes GPU resources before CloseWindow().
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

    private static readonly Color WarmLampBloomColor = new(255, 220, 140, 115);
    private static readonly Color KeypadNormalBloomColor = new(74, 222, 128, 125);
    private static readonly Color KeypadAlarmBloomColor = new(244, 63, 94, 150);
    private static readonly Color LaserBloomColor = new(244, 63, 94, 120);

    private Shader _bloomShader;
    private RenderTexture2D _emissiveTarget;
    private Texture2D _glowTexture;
    private int _targetWidth;
    private int _targetHeight;
    private bool _isLoaded;
    private bool _initAttempted;
    private bool _isDisposed;

    public bool IsActive => _isLoaded && !_isDisposed;

    public void DrawBloomOverlay(
        GameContext context,
        IReadOnlyList<LaserTripwire> lasers,
        IReadOnlyList<Vector2> keypadPositions,
        LevelVisualProfile profile)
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
        Raylib.BeginTextureMode(_emissiveTarget);
        Raylib.ClearBackground(Color.Blank);
        Raylib.BeginBlendMode(BlendMode.Additive);

        if (context.AreLobbyLightsPowered)
        {
            DrawPointHalos(camera, profile.WarmLampPositions, LampElevationY, LampHaloSize, WarmLampBloomColor);
        }

        Color keypadColor = context.IsAlarmTriggered ? KeypadAlarmBloomColor : KeypadNormalBloomColor;
        DrawPointHalos(camera, keypadPositions, KeypadElevationY, KeypadHaloSize, keypadColor);
        DrawLaserHalos(camera, lasers);
        Raylib.EndBlendMode();
        Raylib.EndTextureMode();

        var sourceRect = new Rectangle(0f, 0f, _emissiveTarget.Texture.Width, -_emissiveTarget.Texture.Height);
        var destRect = new Rectangle(0f, 0f, _targetWidth, _targetHeight);
        Raylib.BeginBlendMode(BlendMode.Additive);
        Raylib.BeginShaderMode(_bloomShader);
        Raylib.DrawTexturePro(_emissiveTarget.Texture, sourceRect, destRect, Vector2.Zero, 0f, Color.White);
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
        if (!Raylib.IsWindowReady())
        {
            _isLoaded = false;
            return;
        }

        UnloadResources();
    }

    private void DrawPointHalos(Camera3D camera, IReadOnlyList<Vector2> positions, float elevationY, float haloSize, Color tint)
    {
        foreach (Vector2 pos in positions)
        {
            if (TryProjectInFrontOfCamera(new Vector3(pos.X, elevationY, pos.Y), camera, out Vector2 screenPos))
            {
                DrawGlowSprite(screenPos, haloSize, tint);
            }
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
                Vector2 sample2D = Vector2.Lerp(laser.Origin, laser.BeamEnd, (float)i / LaserMidpointSamples);
                if (TryProjectInFrontOfCamera(new Vector3(sample2D.X, LaserElevationY, sample2D.Y), camera, out Vector2 screenPos))
                {
                    DrawGlowSprite(screenPos, LaserHaloSize, LaserBloomColor);
                }
            }
        }
    }

    private void DrawGlowSprite(Vector2 screenCenter, float size, Color tint)
    {
        var source = new Rectangle(0f, 0f, _glowTexture.Width, _glowTexture.Height);
        var dest = new Rectangle(screenCenter.X - (size * HalfScale), screenCenter.Y - (size * HalfScale), size, size);
        Raylib.DrawTexturePro(_glowTexture, source, dest, Vector2.Zero, 0f, tint);
    }

    private static bool TryProjectInFrontOfCamera(Vector3 worldPos, Camera3D camera, out Vector2 screenPos)
    {
        Vector3 forward = camera.Target - camera.Position;
        if (Vector3.Dot(worldPos - camera.Position, forward) <= 0f)
        {
            screenPos = default;
            return false;
        }

        screenPos = Raylib.GetWorldToScreen(worldPos, camera);
        return true;
    }

    private void EnsureInitialized()
    {
        int width = Math.Max(1, Raylib.GetScreenWidth());
        int height = Math.Max(1, Raylib.GetScreenHeight());
        if (_isLoaded)
        {
            if (width != _targetWidth || height != _targetHeight)
            {
                Raylib.UnloadRenderTexture(_emissiveTarget);
                _emissiveTarget = Raylib.LoadRenderTexture(width, height);
                _targetWidth = width;
                _targetHeight = height;
            }
            return;
        }

        if (_initAttempted || !File.Exists(BloomShaderPath)) return;
        _initAttempted = true;
        _bloomShader = Raylib.LoadShader(null, BloomShaderPath);
        if (_bloomShader.Id == 0) return;

        _emissiveTarget = Raylib.LoadRenderTexture(width, height);
        Image radialImage = Raylib.GenImageGradientRadial(GlowTextureSize, GlowTextureSize, GlowRadialDensity, Color.White, Color.Blank);
        _glowTexture = Raylib.LoadTextureFromImage(radialImage);
        Raylib.UnloadImage(radialImage);

        _targetWidth = width;
        _targetHeight = height;
        _isLoaded = _emissiveTarget.Id > 0 && _glowTexture.Id > 0;
        if (!_isLoaded) UnloadResources();
    }

    private void UnloadResources()
    {
        if (_glowTexture.Id > 0) Raylib.UnloadTexture(_glowTexture);
        if (_emissiveTarget.Id > 0) Raylib.UnloadRenderTexture(_emissiveTarget);
        if (_bloomShader.Id > 0) Raylib.UnloadShader(_bloomShader);
        _glowTexture = default;
        _emissiveTarget = default;
        _bloomShader = default;
        _isLoaded = false;
    }
}
