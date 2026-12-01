using System.Numerics;
using System.Text.Json;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.WorldLighting;

namespace ShadowHeist.PlayerSystem.Gadgets;

/// <summary>
/// Suppressed pistol gadget with limited rounds that disables lights or fuseboxes on direct line-of-sight hits.
/// </summary>
public sealed class SuppressedPistol : IGadget
{
    public const int DefaultRounds = 4;
    public const float DefaultMaxRange = 480f;
    public const float DefaultSuppressedNoiseRadius = 55f;
    public const float DefaultTargetHitRadius = 24f;

    private const string ShotNoiseSource = "Gadget:SuppressedPistol";
    private const string LobbyLightsPowerGroupId = "lobby_lights";
    private const string FuseInteractableKeyword = "fuse";
    private const string LampObstacleKind = "lamp";
    private const float MinDirectionLengthSq = 0.0001f;
    private const float TargetColliderTolerance = 16f;
    private const float CenterHalfFactor = 0.5f;

    private static readonly JsonSerializerOptions MapJsonOptions = new() { PropertyNameCaseInsensitive = true, IncludeFields = true };

    private IReadOnlyList<RectangleBounds>? _walls;
    private IReadOnlyList<Vector2>? _lightPositions;

    public string Name => "Suppressed Pistol";
    public int MaxRounds { get; }
    public int RemainingCharges { get; private set; }
    public float MaxRange { get; }
    public float SuppressedNoiseRadius { get; }
    public float FacingDegrees { get; set; }
    public Vector2 LastShotOrigin { get; private set; }
    public Vector2 LastShotEnd { get; private set; }
    public bool LastShotDisabledLight { get; private set; }

    public SuppressedPistol(int initialRounds = DefaultRounds, float maxRange = DefaultMaxRange, float suppressedNoiseRadius = DefaultSuppressedNoiseRadius)
    {
        MaxRounds = Math.Max(0, initialRounds);
        RemainingCharges = MaxRounds;
        MaxRange = MathF.Max(0f, maxRange);
        SuppressedNoiseRadius = MathF.Max(0f, suppressedNoiseRadius);
    }

    public static IReadOnlyList<Vector2> ResolveLevelLightTargets(GameContext context)
    {
        var targets = context.Interactables
            .Where(item => item.Id.Contains(FuseInteractableKeyword, StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Position)
            .ToList();

        if (ResolveExistingMapPath(context.SelectedMapPath) is string mapPath)
        {
            LevelMapDto? dto = JsonSerializer.Deserialize<LevelMapDto>(File.ReadAllText(mapPath), MapJsonOptions);
            if (dto?.Obstacles is not null)
            {
                targets.AddRange(dto.Obstacles
                    .Where(o => string.Equals(o.Kind, LampObstacleKind, StringComparison.OrdinalIgnoreCase))
                    .Select(o => new Vector2(o.X + (o.Width * CenterHalfFactor), o.Y + (o.Height * CenterHalfFactor))));
            }
        }

        return targets;
    }

    public void SetEnvironment(IReadOnlyList<RectangleBounds>? walls, IReadOnlyList<Vector2>? lightPositions = null)
    {
        _walls = walls;
        _lightPositions = lightPositions;
    }

    public bool TryUse(Vector2 origin, Vector2 target, GameEventBus eventBus)
    {
        ArgumentNullException.ThrowIfNull(eventBus);
        if (RemainingCharges <= 0) return false;

        Vector2 direction = ResolveShotDirection(origin, target);
        float wallDistance = _walls is { Count: > 0 } walls
            ? VisionRaycaster.FindClosestWallHitDistance(origin, direction, MaxRange, walls)
            : MaxRange;

        IReadOnlyList<Vector2> lights = _lightPositions ?? Array.Empty<Vector2>();
        bool hitLight = TryFindClosestLightAlongRay(origin, direction, wallDistance, lights, out Vector2 lightHitPoint);

        RemainingCharges--;
        LastShotOrigin = origin;
        LastShotEnd = hitLight ? lightHitPoint : origin + (direction * wallDistance);
        LastShotDisabledLight = hitLight;

        if (SuppressedNoiseRadius > 0f)
            eventBus.Publish(new NoiseEmittedEvent(origin, SuppressedNoiseRadius, ShotNoiseSource, NoiseCategory.Player));
        if (hitLight)
            eventBus.Publish(new PowerStateChangedEvent(LobbyLightsPowerGroupId, IsPowered: false));

        return true;
    }

    private static string? ResolveExistingMapPath(string? mapPath)
    {
        if (string.IsNullOrWhiteSpace(mapPath)) return null;
        if (File.Exists(mapPath)) return mapPath;
        string baseRelative = Path.Combine(AppContext.BaseDirectory, mapPath);
        return File.Exists(baseRelative) ? baseRelative : null;
    }

    private Vector2 ResolveShotDirection(Vector2 origin, Vector2 target)
    {
        Vector2 delta = target - origin;
        if (delta.LengthSquared() > MinDirectionLengthSq) return Vector2.Normalize(delta);

        float radians = FacingDegrees * HeistConstants.DegToRad;
        return new Vector2(MathF.Cos(radians), MathF.Sin(radians));
    }

    private static bool TryFindClosestLightAlongRay(
        Vector2 origin, Vector2 direction, float wallDistance, IReadOnlyList<Vector2> lights, out Vector2 hitLightPos)
    {
        hitLightPos = Vector2.Zero;
        float closestDistance = wallDistance + TargetColliderTolerance;
        Vector2 wallHitPoint = origin + (direction * wallDistance);
        float hitRadiusSq = DefaultTargetHitRadius * DefaultTargetHitRadius;
        float colliderToleranceSq = TargetColliderTolerance * TargetColliderTolerance;
        bool found = false;

        foreach (Vector2 lightPos in lights)
        {
            float projection = Vector2.Dot(lightPos - origin, direction);
            if (projection < 0f || projection > closestDistance) continue;
            if (projection > wallDistance && Vector2.DistanceSquared(wallHitPoint, lightPos) > colliderToleranceSq) continue;

            Vector2 closestPointOnRay = origin + (direction * projection);
            if (Vector2.DistanceSquared(closestPointOnRay, lightPos) <= hitRadiusSq)
            {
                closestDistance = projection;
                hitLightPos = lightPos;
                found = true;
            }
        }

        return found;
    }
}
