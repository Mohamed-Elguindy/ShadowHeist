using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.GuardAI;
using ShadowHeist.GuardAI.Pathfinding;
using ShadowHeist.GuardAI.States;
using ShadowHeist.HeistWorld.Interactables;
using ShadowHeist.WorldLighting;
using Xunit;

namespace ShadowHeist.Tests;

/// <summary>
/// Unit tests for SuspiciousState noise investigation (Ticket #13) and AStarPathfinder (Ticket #14).
/// </summary>
public sealed class GuardPathfindingTests
{
    [Fact]
    public void Guard_TransitionsToSuspiciousState_WhenNoiseEmittedWithinRadius()
    {
        var waypoints = new List<Vector2> { new(100f, 100f), new(200f, 100f) };
        var guard = new Guard("guard_1", new Vector2(100f, 100f), waypoints);
        var noise = new NoiseEmittedEvent(new Vector2(220f, 100f), Radius: 150f, SourceName: "Sprint");

        bool heard = guard.OnNoiseEmitted(noise);

        Assert.True(heard);
        var suspicious = Assert.IsType<SuspiciousState>(guard.CurrentState);
        Assert.Equal("Suspicious", suspicious.StateName);
        Assert.Equal(new Vector2(220f, 100f), suspicious.InvestigationTarget);
    }

    [Fact]
    public void Guard_IgnoresNoiseEmittedEvent_WhenOutsideHearingRadius()
    {
        var waypoints = new List<Vector2> { new(100f, 100f), new(200f, 100f) };
        var guard = new Guard("guard_1", new Vector2(100f, 100f), waypoints);
        var distantNoise = new NoiseEmittedEvent(new Vector2(500f, 500f), Radius: 80f, SourceName: "Walk");

        bool heard = guard.OnNoiseEmitted(distantNoise);

        Assert.False(heard);
        Assert.IsType<PatrolState>(guard.CurrentState);
    }

    [Fact]
    public void SuspiciousState_InvestigatesTarget_AndReturnsToPatrolWhenTimerExpires()
    {
        using var context = new GameContext();
        var waypoints = new List<Vector2> { new(100f, 100f), new(200f, 100f) };
        var guard = new Guard("guard_1", new Vector2(100f, 100f), waypoints, moveSpeed: 100f);

        guard.OnNoiseEmitted(new NoiseEmittedEvent(new Vector2(150f, 100f), Radius: 200f, SourceName: "Coin"));
        var suspicious = Assert.IsType<SuspiciousState>(guard.CurrentState);

        guard.Update(0.5f, context);
        Assert.True(suspicious.IsInvestigating);
        Assert.Equal(new Vector2(150f, 100f), guard.Position);

        guard.Update(2.6f, context);
        Assert.IsType<PatrolState>(guard.CurrentState);
    }

    [Fact]
    public void GuardAiModule_SubscribesToEventBus_AndTransitionsNearbyGuardToSuspicious()
    {
        using var context = new GameContext();
        using var module = new GuardAiModule();
        module.Init(context);

        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(360f, 200f), Radius: 100f, SourceName: "PlayerFootstep:Sprint"));

        Assert.IsType<SuspiciousState>(module.Guards[0].CurrentState);
        Assert.IsType<PatrolState>(module.Guards[1].CurrentState);
    }

    [Fact]
    public void AStarPathfinder_FindsDetourPathAroundBlockingWall()
    {
        var walls = new List<RectangleBounds>
        {
            new(144f, 64f, 32f, 224f)
        };

        var start = new Vector2(80f, 160f);
        var goal = new Vector2(240f, 160f);

        IReadOnlyList<Vector2> path = AStarPathfinder.FindPath(start, goal, walls);

        Assert.NotEmpty(path);
        Assert.True(path.Count > 1);
        Assert.Equal(goal, path[^1]);
        Assert.Contains(path, waypoint => waypoint.Y < 64f || waypoint.Y > 288f);
    }

    [Fact]
    public void AStarPathfinder_ReturnsEmptyPath_WhenGoalIsSealedInsideWalls()
    {
        var walls = new List<RectangleBounds>
        {
            new(224f, 224f, 160f, 32f),
            new(224f, 352f, 160f, 32f),
            new(224f, 224f, 32f, 160f),
            new(352f, 224f, 32f, 160f)
        };

        var graph = new GridGraph(walls, cellSize: 32f, mapWidth: 640f, mapHeight: 640f, clearance: 4f);
        IReadOnlyList<Vector2> path = AStarPathfinder.FindPath(graph, new Vector2(64f, 64f), new Vector2(304f, 304f));

        Assert.Empty(path);
    }

    [Fact]
    public void GridGraph_DefaultClearance_MatchesActorRadiusAndKeepsLevel1AndLevel2DoorwaysPassable()
    {
        Assert.True(GridGraph.DefaultClearance >= CollisionHelper.DefaultActorRadius);

        using var bankContext = new GameContext();
        string bankPath = Path.Combine(AppContext.BaseDirectory, "assets", "maps", "level1_city_bank.json");
        MapLoader.LoadFromFile(bankPath, bankContext);
        var bankDoor = new VaultDoor("vault_door", new Vector2(944f, 288f));
        bankContext.Walls.Add(bankDoor.OpenDoorBounds);

        IReadOnlyList<Vector2> bankPathOut = AStarPathfinder.FindPath(
            new Vector2(460f, 288f),
            new Vector2(1060f, 304f),
            bankContext.Walls);
        Assert.NotEmpty(bankPathOut);
        Assert.Equal(new Vector2(1060f, 304f), bankPathOut[^1]);

        using var penthouseContext = new GameContext();
        string penthousePath = Path.Combine(AppContext.BaseDirectory, "assets", "maps", "level2_penthouse.json");
        MapLoader.LoadFromFile(penthousePath, penthouseContext);
        var penthouseDoor = new VaultDoor("vault_door", new Vector2(876f, 248f));
        penthouseContext.Walls.Add(penthouseDoor.OpenDoorBounds);

        IReadOnlyList<Vector2> penthousePathIn = AStarPathfinder.FindPath(
            new Vector2(128f, 640f),
            new Vector2(1020f, 200f),
            penthouseContext.Walls);
        Assert.NotEmpty(penthousePathIn);
        Assert.Equal(new Vector2(1020f, 200f), penthousePathIn[^1]);
    }

    [Fact]
    public void AStarPathfinder_WhenStartAndGoalShareCellAcrossThinWall_DoesNotCutStraightThroughWall()
    {
        var walls = new List<RectangleBounds>
        {
            new(172f, 64f, 16f, 256f)
        };

        var startWorld = new Vector2(166f, 176f);
        var acrossThinWall = new Vector2(190f, 176f);

        IReadOnlyList<Vector2> path = AStarPathfinder.FindPath(startWorld, acrossThinWall, walls);

        Assert.True(
            path.Count == 0 || path.Count > 1,
            "Same-cell thin-wall query should route around rather than returning a single straight waypoint through the wall.");
        Assert.DoesNotContain(path, wp => wp == acrossThinWall && !CollisionHelper.HasLineOfSight(startWorld, wp, walls));
    }

    [Fact]
    public void AStarPathfinder_InvalidatesCache_WhenMiddleWallIsModifiedInPlace()
    {
        var sealedDoor = new RectangleBounds(160f, 64f, 32f, 256f);
        var walls = new List<RectangleBounds>
        {
            new(0f, 0f, 640f, 32f),
            sealedDoor,
            new(0f, 608f, 640f, 32f)
        };

        IReadOnlyList<Vector2> blockedPath = AStarPathfinder.FindPath(new Vector2(80f, 160f), new Vector2(240f, 160f), walls);
        walls[1] = new RectangleBounds(160f, 64f, 32f, 48f);
        IReadOnlyList<Vector2> clearedPath = AStarPathfinder.FindPath(new Vector2(80f, 160f), new Vector2(240f, 160f), walls);

        Assert.True(blockedPath.Count > clearedPath.Count);
        Assert.Contains(blockedPath, wp => wp.Y > 300f);
        Assert.All(clearedPath, wp => Assert.True(wp.Y < 200f));
    }

    [Fact]
    public void Guard_ChasingAroundOpenVaultCorner_ReachesPlayerWithoutGettingStuck()
    {
        using var context = new GameContext();
        string bankPath = Path.Combine(AppContext.BaseDirectory, "assets", "maps", "level1_city_bank.json");
        MapLoader.LoadFromFile(bankPath, context);
        var vaultDoor = new VaultDoor("vault_door", new Vector2(944f, 288f));
        context.Walls.Add(vaultDoor.OpenDoorBounds);
        context.PlayerPosition = new Vector2(840f, 288f);

        var patrol = new[] { new Vector2(1060f, 120f), new Vector2(1060f, 480f) };
        var guard = new Guard("guard_chase", new Vector2(980f, 228f), patrol, moveSpeed: 90f);
        guard.TransitionTo(new AlertChaseState(guard, patrol, context.PlayerPosition));

        for (int frame = 0; frame < 180 && context.Outcome != HeistOutcome.Caught; frame++)
        {
            guard.Update(1f / 60f, context);
        }

        Assert.Equal(HeistOutcome.Caught, context.Outcome);
    }

    [Fact]
    public void AStarPathfinder_FindPath_WhenCalledConcurrentlyAcrossThreads_RemainsThreadSafe()
    {
        var wallsA = new List<RectangleBounds>
        {
            new(0f, 0f, 1280f, 32f),
            new(160f, 64f, 32f, 224f)
        };
        var wallsB = new List<RectangleBounds>
        {
            new(0f, 0f, 1280f, 32f),
            new(160f, 64f, 32f, 48f),
            new(420f, 160f, 32f, 120f)
        };

        Parallel.For(0, 64, i =>
        {
            IReadOnlyList<RectangleBounds> walls = (i & 1) == 0 ? wallsA : wallsB;
            IReadOnlyList<Vector2> path = AStarPathfinder.FindPath(new Vector2(80f, 160f), new Vector2(240f, 160f), walls);
            Assert.NotEmpty(path);
        });
    }
}
