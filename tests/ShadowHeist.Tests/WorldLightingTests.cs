using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.HeistWorld.Interactables;
using ShadowHeist.WorldLighting;
using Xunit;

namespace ShadowHeist.Tests;

public sealed class WorldLightingTests
{
    private const float FloatTolerance = 0.001f;

    [Fact]
    public void LoadFromJson_ValidJson_PopulatesMapDataAndContext()
    {
        using var context = new GameContext();
        const string json = """
        {
          "levelName": "Level 1: City Central Bank",
          "tileSize": 64,
          "width": 20,
          "height": 12,
          "playerSpawn": { "x": 128, "y": 640 },
          "getawayZone": { "x": 64, "y": 640, "width": 128, "height": 96 },
          "walls": [
            { "x": 0, "y": 0, "width": 1280, "height": 32 },
            { "x": 320, "y": 160, "width": 640, "height": 32 }
          ],
          "lasers": [
            { "id": "laser_hall", "x": 336, "y": 386, "direction": { "x": 0, "y": 1 } }
          ]
        }
        """;

        LevelMapData mapData = MapLoader.LoadFromJson(json, context);

        Assert.Equal("Level 1: City Central Bank", mapData.LevelName);
        Assert.Equal(64, mapData.TileSize);
        Assert.Equal(20, mapData.GridWidth);
        Assert.Equal(12, mapData.GridHeight);
        Assert.Equal(new Vector2(128f, 640f), context.PlayerPosition);
        Assert.Equal(new RectangleBounds(64f, 640f, 128f, 96f), mapData.GetawayZone);
        Assert.Equal(2, context.Walls.Count);
        Assert.NotNull(mapData.Lasers);
        Assert.Single(mapData.Lasers!);
        Assert.Equal("laser_hall", mapData.Lasers![0].Id);
        Assert.Equal(new Vector2(336f, 386f), mapData.Lasers[0].Origin);
    }

    [Fact]
    public void LoadFromJson_WhenWallsArrayOmitted_BuildsDefaultPerimeterAndVaultWalls()
    {
        using var context = new GameContext();
        const string json = """
        {
          "levelName": "Level 1: City Central Bank",
          "tileSize": 64,
          "width": 20,
          "height": 12,
          "playerSpawn": { "x": 128, "y": 640 }
        }
        """;

        LevelMapData mapData = MapLoader.LoadFromJson(json, context);

        Assert.Equal(new Vector2(128f, 640f), mapData.PlayerSpawn);
        Assert.NotEmpty(context.Walls);
        Assert.True(context.Walls.Count >= 4);
    }

    [Fact]
    public void ResolveWallCollision_WhenActorIsOutsideWall_ReturnsUnchangedPosition()
    {
        var wall = new RectangleBounds(200f, 200f, 100f, 100f);
        var actorPosition = new Vector2(100f, 100f);
        const float actorRadius = 20f;

        Vector2 resolvedPosition = CollisionHelper.ResolveWallCollision(actorPosition, actorRadius, new[] { wall });

        Assert.Equal(actorPosition, resolvedPosition);
    }

    [Fact]
    public void ResolveWallCollision_WhenActorOverlapsLeftWallEdge_PushesActorOutwardLeft()
    {
        var wall = new RectangleBounds(100f, 100f, 200f, 50f);
        var actorPosition = new Vector2(90f, 125f);
        const float actorRadius = 20f;

        Vector2 resolvedPosition = CollisionHelper.ResolveWallCollision(actorPosition, actorRadius, new[] { wall });

        Assert.Equal(80f, resolvedPosition.X, FloatTolerance);
        Assert.Equal(125f, resolvedPosition.Y, FloatTolerance);
    }

    [Fact]
    public void ResolveWallCollision_WhenActorMovesDiagonallyIntoHorizontalWall_SlidesAlongXAxis()
    {
        var topWall = new RectangleBounds(0f, 0f, 1280f, 32f);
        var actorPosition = new Vector2(350f, 40f);
        const float actorRadius = 18f;

        Vector2 resolvedPosition = CollisionHelper.ResolveWallCollision(actorPosition, actorRadius, new[] { topWall });

        Assert.Equal(350f, resolvedPosition.X, FloatTolerance);
        Assert.Equal(50f, resolvedPosition.Y, FloatTolerance);
    }

    [Fact]
    public void ResolveWallCollision_WhenActorCenterIsInsideWall_EjectsToNearestEdge()
    {
        var wall = new RectangleBounds(100f, 100f, 100f, 100f);
        var actorPosition = new Vector2(150f, 105f);
        const float actorRadius = 15f;

        Vector2 resolvedPosition = CollisionHelper.ResolveWallCollision(actorPosition, actorRadius, new[] { wall });

        Assert.Equal(150f, resolvedPosition.X, FloatTolerance);
        Assert.Equal(85f, resolvedPosition.Y, FloatTolerance);
    }

    [Fact]
    public void LoadFromJson_WithObstacles_PopulatesMapObstaclesAndCollisionWalls()
    {
        using var context = new GameContext();
        const string json = """
        {
          "levelName": "Bank Obstacles",
          "tileSize": 64,
          "width": 20,
          "height": 12,
          "obstacles": [
            { "kind": "sofa", "x": 74, "y": 388, "width": 44, "height": 104 }
          ]
        }
        """;

        LevelMapData mapData = MapLoader.LoadFromJson(json, context);

        Assert.Single(mapData.Obstacles!);
        Assert.Contains(new RectangleBounds(74f, 388f, 44f, 104f), context.Walls);
    }

    [Fact]
    public void HasLineOfSight_ReturnsFalse_WhenWallIsBetweenPoints()
    {
        var walls = new[] { new RectangleBounds(150f, 50f, 32f, 200f) };

        Assert.False(CollisionHelper.HasLineOfSight(new Vector2(100f, 150f), new Vector2(220f, 150f), walls));
        Assert.True(CollisionHelper.HasLineOfSight(new Vector2(100f, 150f), new Vector2(130f, 150f), walls));
    }

    [Fact]
    public void Level1CityBankJson_HasNoWallOverlapsWithObstaclesOrGuardWaypointsAndHasValidLasers()
    {
        using var context = new GameContext();
        string mapPath = Path.Combine(AppContext.BaseDirectory, "assets", "maps", "level1_city_bank.json");
        LevelMapData mapData = MapLoader.LoadFromFile(mapPath, context);

        Assert.NotNull(mapData.Obstacles);
        Assert.NotNull(mapData.Guards);
        Assert.NotNull(mapData.Interactables);
        Assert.NotNull(mapData.Lasers);
        Assert.NotEmpty(mapData.Lasers!);

        foreach (MapPropObstacle obstacle in mapData.Obstacles!)
        {
            RectangleBounds ob = obstacle.ToBounds();
            foreach (RectangleBounds wall in mapData.Walls)
            {
                bool overlaps = ob.X < wall.X + wall.Width && ob.X + ob.Width > wall.X &&
                                ob.Y < wall.Y + wall.Height && ob.Y + ob.Height > wall.Y;
                Assert.False(overlaps, $"Obstacle {obstacle.Kind} at ({ob.X},{ob.Y}) overlaps wall ({wall.X},{wall.Y}).");
            }
        }

        foreach (MapGuardDto guard in mapData.Guards!)
        {
            foreach (Vector2 wp in guard.Waypoints)
            {
                Vector2 resolved = CollisionHelper.ResolveWallCollision(wp, CollisionHelper.DefaultActorRadius, context.Walls);
                Assert.Equal(wp, resolved);
            }
        }

        foreach (LaserSpawnData spawn in mapData.Lasers!)
        {
            var laser = new LaserTripwire(spawn.Id, spawn.Origin, spawn.Direction);
            laser.Update(context);
            Assert.NotEqual(laser.Origin, laser.BeamEnd);
        }

        Assert.NotNull(mapData.GlassHazards);
        Assert.NotEmpty(mapData.GlassHazards!);
        foreach (GlassHazardSpawnData glass in mapData.GlassHazards!)
        {
            RectangleBounds gb = glass.Bounds;
            foreach (RectangleBounds wall in mapData.Walls)
            {
                bool overlaps = gb.X < wall.X + wall.Width && gb.X + gb.Width > wall.X &&
                                gb.Y < wall.Y + wall.Height && gb.Y + gb.Height > wall.Y;
                Assert.False(overlaps, $"Glass hazard {glass.Id} at ({gb.X},{gb.Y}) overlaps wall ({wall.X},{wall.Y}).");
            }
        }
    }

    [Fact]
    public void CastRay_WhenWallBlocksRay_ClipsRayAtNearestWallEdge()
    {
        var origin = new Vector2(100f, 100f);
        var direction = Vector2.UnitX;
        var wall = new RectangleBounds(220f, 50f, 40f, 100f);

        Vector2 hitPoint = VisionRaycaster.CastRay(origin, direction, maxDistance: 500f, new[] { wall });

        Assert.Equal(220f, hitPoint.X, FloatTolerance);
        Assert.Equal(100f, hitPoint.Y, FloatTolerance);
    }

    [Fact]
    public void CastRay_WhenNoWallBlocksRay_ReachesFullMaxDistance()
    {
        var origin = new Vector2(100f, 100f);
        var direction = Vector2.UnitY;
        var distantWall = new RectangleBounds(500f, 500f, 64f, 64f);

        Vector2 hitPoint = VisionRaycaster.CastRay(origin, direction, maxDistance: 200f, new[] { distantWall });

        Assert.Equal(100f, hitPoint.X, FloatTolerance);
        Assert.Equal(300f, hitPoint.Y, FloatTolerance);
    }

    [Fact]
    public void CastRay_WhenOriginIsInsideWall_ReturnsOriginImmediately()
    {
        var wall = new RectangleBounds(100f, 100f, 80f, 80f);
        var originInsideWall = new Vector2(140f, 140f);

        Vector2 hitPoint = VisionRaycaster.CastRay(originInsideWall, Vector2.UnitX, maxDistance: 300f, new[] { wall });

        Assert.Equal(originInsideWall, hitPoint);
    }

    [Fact]
    public void ComputeVisionCone_ReturnsOriginPlusClippedFanVertices()
    {
        var origin = new Vector2(100f, 100f);
        var wallInFront = new RectangleBounds(200f, 0f, 32f, 300f);
        const int rayCount = 8;

        IReadOnlyList<Vector2> coneVertices = VisionRaycaster.ComputeVisionCone(
            origin,
            facingDegrees: 0f,
            new[] { wallInFront },
            fovDegrees: 60f,
            maxDistance: 300f,
            rayCount: rayCount);

        Assert.Equal(rayCount + 2, coneVertices.Count);
        Assert.Equal(origin, coneVertices[0]);
        Assert.All(coneVertices, vertex => Assert.True(vertex.X <= 200f + FloatTolerance));
    }

    [Fact]
    public void LaserTripwire_WhenPlayerCrossesActiveBeam_TriggersAlarmAndPublishesEvent()
    {
        using var context = new GameContext();
        context.Walls.Add(new RectangleBounds(0f, 500f, 600f, 32f));
        context.PlayerPosition = new Vector2(205f, 300f);

        AlarmTriggeredEvent? publishedEvent = null;
        context.EventBus.Subscribe<AlarmTriggeredEvent>(evt => publishedEvent = evt);

        var laser = new LaserTripwire("laser_vault", new Vector2(200f, 100f), Vector2.UnitY);

        laser.Update(context, actorRadius: 18f);

        Assert.Equal(new Vector2(200f, 500f), laser.BeamEnd);
        Assert.True(laser.HasTriggeredAlarm);
        Assert.True(context.IsAlarmTriggered);
        Assert.NotNull(publishedEvent);
        Assert.Equal("LaserTripwire:laser_vault", publishedEvent.Value.Reason);
    }

    [Fact]
    public void LaserTripwire_WhenUpdatedMultipleTimesOnBeam_PublishesEventOnlyOnce()
    {
        using var context = new GameContext();
        context.Walls.Add(new RectangleBounds(0f, 500f, 600f, 32f));
        context.PlayerPosition = new Vector2(200f, 300f);

        int publishedCount = 0;
        context.EventBus.Subscribe<AlarmTriggeredEvent>(_ => publishedCount++);

        var laser = new LaserTripwire("laser_vault", new Vector2(200f, 100f), Vector2.UnitY);

        laser.Update(context, actorRadius: 18f);
        laser.Update(context, actorRadius: 18f);

        Assert.Equal(1, publishedCount);
        Assert.True(laser.HasTriggeredAlarm);
    }

    [Fact]
    public void LaserTripwire_WhenPlayerIsOutsideBeamOrLaserInactive_DoesNotTriggerAlarm()
    {
        using var context = new GameContext();
        context.Walls.Add(new RectangleBounds(0f, 500f, 600f, 32f));
        context.PlayerPosition = new Vector2(400f, 300f);

        var laser = new LaserTripwire("laser_vault", new Vector2(200f, 100f), Vector2.UnitY);
        laser.Update(context, actorRadius: 18f);

        Assert.False(laser.HasTriggeredAlarm);
        Assert.False(context.IsAlarmTriggered);

        laser.IsActive = false;
        context.PlayerPosition = new Vector2(200f, 250f);
        laser.Update(context, actorRadius: 18f);

        Assert.False(laser.HasTriggeredAlarm);
        Assert.False(context.IsAlarmTriggered);
    }

    [Fact]
    public void LaserTripwire_WhenPlayerPassesThroughBeamBetweenFrames_TriggersAlarm()
    {
        using var context = new GameContext();
        context.Walls.Add(new RectangleBounds(0f, 500f, 600f, 32f));
        var laser = new LaserTripwire("laser_vault", new Vector2(200f, 100f), Vector2.UnitY);

        context.PlayerPosition = new Vector2(170f, 300f);
        laser.Update(context, actorRadius: 12f);
        Assert.False(laser.HasTriggeredAlarm);

        context.PlayerPosition = new Vector2(230f, 300f);
        laser.Update(context, actorRadius: 12f);

        Assert.True(laser.HasTriggeredAlarm);
        Assert.True(context.IsAlarmTriggered);
    }

    [Fact]
    public void BrokenGlassTile_WhenPlayerStepsOntoAndWalksAcrossGlass_EmitsFootstepNoiseSpikes()
    {
        using var context = new GameContext();
        var glassTile = new BrokenGlassTile(
            "glass_corridor",
            new RectangleBounds(100f, 100f, 80f, 60f),
            noiseRadius: 220f,
            stepTriggerDistance: 20f);

        var emittedEvents = new List<NoiseEmittedEvent>();
        context.EventBus.Subscribe<NoiseEmittedEvent>(evt => emittedEvents.Add(evt));

        context.PlayerPosition = new Vector2(50f, 50f);
        Assert.False(glassTile.Update(context));
        Assert.Empty(emittedEvents);

        context.PlayerPosition = new Vector2(110f, 120f);
        Assert.True(glassTile.Update(context));
        Assert.Single(emittedEvents);
        Assert.Equal("BrokenGlass:glass_corridor", emittedEvents[0].SourceName);
        Assert.Equal(NoiseCategory.Player, emittedEvents[0].Category);
        Assert.Equal(220f, emittedEvents[0].Radius, FloatTolerance);

        context.PlayerPosition = new Vector2(118f, 120f);
        Assert.False(glassTile.Update(context));
        Assert.Single(emittedEvents);

        context.PlayerPosition = new Vector2(140f, 120f);
        Assert.True(glassTile.Update(context));
        Assert.Equal(2, emittedEvents.Count);
    }

    [Fact]
    public void ShadowLightingController_WhenPowerCutAndInsideVault_IncreasesAmbientAndZoneDarkness()
    {
        using var context = new GameContext();
        var controller = new ShadowLightingController();
        var lampPosition = new Vector2(84f, 344f);
        var vaultPosition = new Vector2(500f, 280f);

        float litLobbyDarkness = controller.GetZoneDarkness(lampPosition);
        float poweredVaultDarkness = controller.GetZoneDarkness(vaultPosition);

        Assert.True(poweredVaultDarkness > litLobbyDarkness);

        controller.SetPowerState(isPowered: false);
        controller.Update(deltaTime: 1.0f, context);

        Assert.False(controller.IsMainPowerOnline);
        Assert.True(controller.AmbientDarknessIntensity > ShadowLightingController.DefaultPoweredDarkness);
        Assert.True(controller.GetZoneDarkness(lampPosition) > litLobbyDarkness);
    }

    [Fact]
    public void LoadFromJson_WithGlassHazards_PopulatesGlassHazardSpawns()
    {
        using var context = new GameContext();
        const string json = """
        {
          "levelName": "Bank Glass Hazards",
          "tileSize": 64,
          "width": 20,
          "height": 12,
          "glassHazards": [
            { "id": "glass_hall", "x": 420, "y": 580, "width": 60, "height": 44 }
          ]
        }
        """;

        LevelMapData mapData = MapLoader.LoadFromJson(json, context);

        Assert.NotNull(mapData.GlassHazards);
        Assert.Single(mapData.GlassHazards!);
        Assert.Equal("glass_hall", mapData.GlassHazards![0].Id);
        Assert.Equal(new RectangleBounds(420f, 580f, 60f, 44f), mapData.GlassHazards[0].Bounds);
    }

    [Fact]
    public void LoadFromJson_WithEmptyGlassHazardsArray_ReturnsEmptyList()
    {
        using var context = new GameContext();
        const string json = """
        {
          "levelName": "Level 2: Penthouse",
          "tileSize": 64,
          "width": 20,
          "height": 12,
          "glassHazards": []
        }
        """;

        LevelMapData mapData = MapLoader.LoadFromJson(json, context);

        Assert.NotNull(mapData.GlassHazards);
        Assert.Empty(mapData.GlassHazards!);
    }

    [Fact]
    public void Level2PenthouseJson_HasNoWallOverlapsAndHasValidLasersGlassGuardsAndLoot()
    {
        using var context = new GameContext();
        string mapPath = Path.Combine(AppContext.BaseDirectory, "assets", "maps", "level2_penthouse.json");
        LevelMapData mapData = MapLoader.LoadFromFile(mapPath, context);

        Assert.Equal("Level 2: Skyglass Penthouse", mapData.LevelName);
        Assert.NotNull(mapData.Obstacles);
        Assert.NotNull(mapData.Guards);
        Assert.NotNull(mapData.Interactables);
        Assert.NotNull(mapData.Lasers);
        Assert.NotNull(mapData.GlassHazards);
        Assert.True(mapData.Lasers!.Count >= 2);
        Assert.True(mapData.Guards!.Count >= 3);

        int totalCash = mapData.Interactables!
            .Where(i => string.Equals(i.Type, "LootCrate", StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.CashValue);
        Assert.True(totalCash >= HeistConstants.TargetCashGoal);

        foreach (MapPropObstacle obstacle in mapData.Obstacles!)
        {
            RectangleBounds ob = obstacle.ToBounds();
            foreach (RectangleBounds wall in mapData.Walls)
            {
                bool overlaps = ob.X < wall.X + wall.Width && ob.X + ob.Width > wall.X &&
                                ob.Y < wall.Y + wall.Height && ob.Y + ob.Height > wall.Y;
                Assert.False(overlaps, $"Penthouse obstacle {obstacle.Kind} at ({ob.X},{ob.Y}) overlaps wall ({wall.X},{wall.Y}).");
            }
        }

        foreach (GlassHazardSpawnData glass in mapData.GlassHazards!)
        {
            RectangleBounds gb = glass.Bounds;
            foreach (RectangleBounds wall in mapData.Walls)
            {
                bool overlaps = gb.X < wall.X + wall.Width && gb.X + gb.Width > wall.X &&
                                gb.Y < wall.Y + wall.Height && gb.Y + gb.Height > wall.Y;
                Assert.False(overlaps, $"Penthouse glass {glass.Id} at ({gb.X},{gb.Y}) overlaps wall ({wall.X},{wall.Y}).");
            }
        }

        foreach (MapGuardDto guard in mapData.Guards!)
        {
            foreach (Vector2 wp in guard.Waypoints)
            {
                Vector2 resolved = CollisionHelper.ResolveWallCollision(wp, CollisionHelper.DefaultActorRadius, context.Walls);
                Assert.Equal(wp, resolved);
            }
        }

        foreach (LaserSpawnData spawn in mapData.Lasers!)
        {
            var laser = new LaserTripwire(spawn.Id, spawn.Origin, spawn.Direction);
            laser.Update(context);
            Assert.NotEqual(laser.Origin, laser.BeamEnd);
            Assert.Contains(
                mapData.Interactables!,
                i => string.Equals(i.Type, "LaserSwitch", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(i.TargetId, spawn.Id, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void AudioManager_InitializeAndDisposeHeadlessly_DoesNotThrow()
    {
        using var context = new GameContext();
        using var audioManager = new AudioManager();

        audioManager.Initialize(context);
        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(100f, 100f), 120f, "TestStep"));
        context.EventBus.Publish(new AlarmTriggeredEvent(new Vector2(200f, 200f), "LaserTripwire:test"));
        audioManager.Dispose();

        Assert.False(audioManager.IsInitialized);
    }

    [Fact]
    public void WorldLightingModule_WhenInitializedWithPenthouseMap_SpawnsPenthouseLasersAndGlassHazards()
    {
        using var context = new GameContext
        {
            SelectedMapPath = Path.Combine(AppContext.BaseDirectory, "assets", "maps", "level2_penthouse.json")
        };
        using var module = new WorldLightingModule();

        module.Init(context);
        module.Update(0.016f, context);
        module.DrawHud(context);

        Assert.NotNull(module.CurrentMap);
        Assert.Equal("Level 2: Skyglass Penthouse", module.CurrentMap!.LevelName);
        Assert.Equal(2, module.Lasers.Count);
        Assert.Equal(2, module.GlassHazards.Count);
        Assert.NotEmpty(module.PlayerVisionCone);

        float vaultDarkness = module.ShadowLighting.GetZoneDarkness(new Vector2(1054f, 200f));
        float lampDarkness = module.ShadowLighting.GetZoneDarkness(new Vector2(1118f, 561f));
        Assert.True(vaultDarkness > ShadowLightingController.DefaultPoweredDarkness);
        Assert.True(lampDarkness < ShadowLightingController.DefaultPoweredDarkness);
    }

    [Fact]
    public void AudioManager_WhenReinitializedAfterDisposeOrMultipleTimes_HandlesSubscriptionsSafely()
    {
        using var context = new GameContext();
        using var audioManager = new AudioManager();

        audioManager.Initialize(context);
        audioManager.Initialize(context);
        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(100f, 100f), 120f, "PlayerFootstep:Walk"));
        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(100f, 100f), 220f, "BrokenGlass:glass_1"));

        audioManager.Dispose();
        audioManager.Initialize(context);
        context.EventBus.Publish(new AlarmTriggeredEvent(new Vector2(200f, 200f), "LaserTripwire:test"));

        Assert.False(audioManager.IsInitialized);
    }

    [Fact]
    public void ProceduralSoundSynth_AllRecipes_ProduceValidNonSilentRiffWaveBuffers()
    {
        byte[][] clips =
        [
            ProceduralSoundSynth.BuildFootstepWav(isSprint: false),
            ProceduralSoundSynth.BuildFootstepWav(isSprint: true),
            ProceduralSoundSynth.BuildBrokenGlassWav(),
            ProceduralSoundSynth.BuildLootPickupWav(),
            ProceduralSoundSynth.BuildCoinTossWav(),
            ProceduralSoundSynth.BuildEmpBlastWav(),
            ProceduralSoundSynth.BuildPistolShotWav(),
            ProceduralSoundSynth.BuildAlarmSirenWav(withLaserZap: false),
            ProceduralSoundSynth.BuildAlarmSirenWav(withLaserZap: true),
            ProceduralSoundSynth.BuildPowerSwitchWav(powerOn: false),
            ProceduralSoundSynth.BuildPowerSwitchWav(powerOn: true),
            SecurityCueSynth.BuildHackActiveWav(),
            ProceduralSoundSynth.BuildOutcomeWav(isVictory: true),
            ProceduralSoundSynth.BuildOutcomeWav(isVictory: false)
        ];

        foreach (byte[] wav in clips)
        {
            Assert.True(wav.Length > 44);
            Assert.Equal((byte)'R', wav[0]);
            Assert.Equal((byte)'I', wav[1]);
            Assert.Equal((byte)'F', wav[2]);
            Assert.Equal((byte)'F', wav[3]);
            Assert.Contains(wav.Skip(44), b => b != 0);
        }
    }

    [Fact]
    public void AudioAssets_AllRequiredFiles_ExistAndAreNonEmptyInOutputDirectory()
    {
        string audioDir = Path.Combine(AppContext.BaseDirectory, "assets", "audio");

        foreach (string fileName in AudioManager.RequiredAudioFiles)
        {
            string fullPath = Path.Combine(audioDir, fileName);
            Assert.True(File.Exists(fullPath), $"Missing audio asset: {fullPath}");
            Assert.True(new FileInfo(fullPath).Length > 0, $"Empty audio asset: {fullPath}");
        }
    }

    [Fact]
    public void AudioManager_SyncStateAcrossEntryAndEscapeCutscenes_DoesNotThrowHeadlessly()
    {
        using var manager = new AudioManager();
        var context = new GameContext();
        context.Cutscene.IsEnabled = true;
        manager.Initialize(context);

        context.Cutscene.BeginEntry(context.PlayerPosition);
        manager.SyncState(context);
        context.Cutscene.Update(HeistCutsceneController.EntryDriveDurationSeconds);
        manager.SyncState(context);
        context.Cutscene.Update(HeistCutsceneController.EntryWalkDurationSeconds);
        manager.SyncState(context);

        context.Cutscene.BeginEscape(context.PlayerPosition);
        manager.SyncState(context);
        context.Cutscene.Update(HeistCutsceneController.EscapeBoardDurationSeconds);
        manager.SyncState(context);
        context.Cutscene.Update(HeistCutsceneController.EscapeDriveDurationSeconds);
        manager.SyncState(context);
    }

    [Fact]
    public void AudioManager_SyncStateAcrossKeypadHackAndVaultDoorOpen_DoesNotThrowHeadlessly()
    {
        using var manager = new AudioManager();
        var context = new GameContext();
        var door = new ShadowHeist.HeistWorld.Interactables.VaultDoor("vault_door", new System.Numerics.Vector2(100f, 100f));
        var keypad = new ShadowHeist.HeistWorld.Interactables.KeypadTerminal("vault_keypad", new System.Numerics.Vector2(100f, 120f), door.Id);
        context.Interactables.Add(door);
        context.Interactables.Add(keypad);
        context.PlayerPosition = keypad.Position;
        manager.Initialize(context);

        keypad.Hold(0.5f, context, context.EventBus);
        manager.SyncState(context);
        keypad.Release();
        manager.SyncState(context);

        keypad.Hold(ShadowHeist.HeistWorld.Interactables.KeypadTerminal.HackDurationSeconds, context, context.EventBus);
        manager.SyncState(context);

        context.PlayerPosition = door.Position;
        door.OnInteract(context, context.EventBus);
        manager.SyncState(context);

        Assert.Contains(SoundCue.HackActive, manager.TriggeredCues);
        Assert.Contains(SoundCue.HackActive, manager.StoppedCues);
        Assert.Contains(SoundCue.HackComplete, manager.TriggeredCues);
        Assert.Contains(SoundCue.VaultDoorOpen, manager.TriggeredCues);
    }

    [Fact]
    public void AudioManager_NoiseAndEmpRouting_RoutesGadgetsIgnoresUnknownAndKeepsGaitForFootstepsOnly()
    {
        using var manager = new AudioManager();
        var context = new GameContext();
        manager.Initialize(context);

        context.UpdateAll(0.5f);
        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(50f, 50f), 120f, "DebugClickNoise"));
        Assert.Empty(manager.TriggeredCues);

        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(60f, 60f), 280f, "Gadget:Coin", NoiseCategory.Distraction));
        Assert.Equal(SoundCue.CoinToss, manager.TriggeredCues[^1]);
        Assert.True(manager.IsNextStepLeft);

        context.EventBus.Publish(new EmpDetonatedEvent(new Vector2(80f, 80f), 220f, 6f));
        Assert.Equal(SoundCue.EmpBlast, manager.TriggeredCues[^1]);
        Assert.True(manager.IsNextStepLeft);

        int countBeforeShotNoise = manager.TriggeredCues.Count;
        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(85f, 85f), 55f, "Gadget:SuppressedPistol"));
        Assert.Equal(countBeforeShotNoise, manager.TriggeredCues.Count);

        context.EventBus.Publish(new PistolShotEvent(new Vector2(85f, 85f), new Vector2(180f, 85f)));
        Assert.Equal(SoundCue.PistolShot, manager.TriggeredCues[^1]);
        Assert.True(manager.IsNextStepLeft);

        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(90f, 90f), 220f, "BrokenGlass:glass_1"));
        Assert.Equal(SoundCue.GlassCrunch, manager.TriggeredCues[^1]);
        Assert.Equal(1.0f, manager.LastPlayedPitch);
        Assert.True(manager.IsNextStepLeft);

        context.UpdateAll(0.5f);
        context.EventBus.Publish(new NoiseEmittedEvent(new Vector2(100f, 100f), 120f, "PlayerFootstep:Walk"));
        Assert.Equal(SoundCue.WalkStep, manager.TriggeredCues[^1]);
        Assert.False(manager.IsNextStepLeft);
        Assert.NotNull(CueSoundBank.ResolveExistingPath("coin_toss.wav"));
    }

    [Fact]
    public void CutsceneAudioTracker_WhenEntryCutsceneIsSkipped_StopsEntryCarCues()
    {
        using var manager = new AudioManager();
        var context = new GameContext();
        context.Cutscene.IsEnabled = true;
        manager.Initialize(context);

        context.Cutscene.BeginEntry(context.PlayerPosition);
        manager.SyncState(context);
        context.Cutscene.SkipEntry();
        manager.SyncState(context);

        Assert.Contains(SoundCue.CarArrive, manager.StoppedCues);
        Assert.Contains(SoundCue.CarDoorOpen, manager.StoppedCues);
    }
}
