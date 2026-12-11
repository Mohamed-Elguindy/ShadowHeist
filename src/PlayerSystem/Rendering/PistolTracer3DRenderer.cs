using System.Numerics;
using Raylib_cs;

namespace ShadowHeist.PlayerSystem.Rendering;

/// <summary>
/// Renders fading 3D suppressed bullet tracer beams, muzzle flashes, and light/wall impact sparks.
/// </summary>
public sealed class PistolTracer3DRenderer
{
    private const float TracerDurationSeconds = 0.28f;
    private const float MuzzleElevationY = 34f;
    private const float LampImpactElevationY = 64f;
    private const float MuzzleFlashRadius = 3.6f;
    private const float ImpactSparkRadius = 6.5f;
    private const float ImpactRingHeight = 0.6f;
    private const int ImpactRingSides = 16;

    private static readonly Color TracerColor = new(186, 230, 253, 240);
    private static readonly Color MuzzleFlashColor = new(253, 224, 71, 220);
    private static readonly Color LightDisableSparkColor = new(250, 204, 21, 240);
    private static readonly Color WallImpactSparkColor = new(226, 232, 240, 200);

    private readonly List<TracerEffect> _tracers = new();

    public void Reset() => _tracers.Clear();

    public void RecordShot(Vector2 origin, Vector2 endPoint, bool hitLight) =>
        _tracers.Add(new TracerEffect(origin, endPoint, hitLight, Age: 0f));

    public void Update(float deltaTime)
    {
        float safeDelta = MathF.Max(0f, deltaTime);
        for (int i = _tracers.Count - 1; i >= 0; i--)
        {
            TracerEffect updated = _tracers[i] with { Age = _tracers[i].Age + safeDelta };
            if (updated.Age >= TracerDurationSeconds)
            {
                _tracers.RemoveAt(i);
            }
            else
            {
                _tracers[i] = updated;
            }
        }
    }

    public void Draw()
    {
        if (_tracers.Count == 0)
        {
            return;
        }

        Rlgl.DisableDepthMask();
        foreach (TracerEffect tracer in _tracers)
        {
            DrawSingleTracer(tracer);
        }

        Rlgl.EnableDepthMask();
    }

    private static void DrawSingleTracer(TracerEffect tracer)
    {
        float progress = Math.Clamp(tracer.Age / TracerDurationSeconds, 0f, 1f);
        float fade = 1f - progress;

        var start = new Vector3(tracer.Origin.X, MuzzleElevationY, tracer.Origin.Y);
        float endY = tracer.HitLight ? LampImpactElevationY : MuzzleElevationY;
        var end = new Vector3(tracer.EndPoint.X, endY, tracer.EndPoint.Y);

        var lineColor = WithAlpha(TracerColor, fade);
        var muzzleColor = WithAlpha(MuzzleFlashColor, fade);
        Color baseImpactColor = tracer.HitLight ? LightDisableSparkColor : WallImpactSparkColor;
        var impactColor = WithAlpha(baseImpactColor, fade);

        Raylib.DrawLine3D(start, end, lineColor);
        Raylib.DrawSphere(start, MuzzleFlashRadius * fade, muzzleColor);
        Raylib.DrawSphere(end, ImpactSparkRadius * fade, impactColor);
        Raylib.DrawCylinderWires(
            end,
            ImpactSparkRadius * (1f + progress),
            ImpactSparkRadius * (1f + progress),
            ImpactRingHeight,
            ImpactRingSides,
            impactColor);
    }

    private static Color WithAlpha(Color color, float factor) =>
        new(color.R, color.G, color.B, (byte)(color.A * factor));

    private readonly record struct TracerEffect(Vector2 Origin, Vector2 EndPoint, bool HitLight, float Age);
}
