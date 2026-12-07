using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.GuardAI;
using ShadowHeist.PlayerSystem;
using ShadowHeist.PlayerSystem.Gadgets;
using ShadowHeist.WorldLighting;
using Xunit;

namespace ShadowHeist.Tests;

public sealed class SuppressedPistolTests
{
    private const float FloatTolerance = 0.01f;

    [Fact]
    public void SuppressedPistol_ConsumesRoundPerShotAndStopsWhenEmpty()
    {
        var eventBus = new GameEventBus();
        var pistol = new SuppressedPistol(initialRounds: 2, maxRange: 300f);
        var noises = new List<NoiseEmittedEvent>();
        eventBus.Subscribe<NoiseEmittedEvent>(evt => noises.Add(evt));

        Assert.True(pistol.TryUse(Vector2.Zero, new Vector2(150f, 0f), eventBus));
        Assert.True(pistol.TryUse(Vector2.Zero, new Vector2(150f, 0f), eventBus));
        Assert.False(pistol.TryUse(Vector2.Zero, new Vector2(150f, 0f), eventBus));

        Assert.Equal(0, pistol.RemainingCharges);
        Assert.Equal(2, noises.Count);
        Assert.Equal(SuppressedPistol.DefaultSuppressedNoiseRadius, noises[0].Radius, FloatTolerance);
    }

    [Fact]
    public void SuppressedPistol_ClipsTracerAtWallAndDoesNotHitLampBehindWall()
    {
        var eventBus = new GameEventBus();
        var walls = new[] { new RectangleBounds(180f, 50f, 32f, 200f) };
        var lights = new[] { new Vector2(280f, 150f) };
        var powerEvents = new List<PowerStateChangedEvent>();
        eventBus.Subscribe<PowerStateChangedEvent>(evt => powerEvents.Add(evt));

        var pistol = new SuppressedPistol(initialRounds: 2, maxRange: 400f);
        pistol.SetEnvironment(walls, lights);

        Assert.True(pistol.TryUse(new Vector2(100f, 150f), new Vector2(300f, 150f), eventBus));
        Assert.False(pistol.LastShotDisabledLight);
        Assert.Equal(180f, pistol.LastShotEnd.X, 0.5f);
        Assert.Empty(powerEvents);
    }

    [Fact]
    public void SuppressedPistol_DisablesLights_WhenShotHitsLampWithClearLineOfSight()
    {
        using var context = new GameContext();
        context.InitializeAll();
        var lights = new[] { new Vector2(240f, 150f) };

        var pistol = new SuppressedPistol(initialRounds: 4, maxRange: 400f);
        pistol.SetEnvironment(Array.Empty<RectangleBounds>(), lights);

        Assert.True(pistol.TryUse(new Vector2(100f, 150f), new Vector2(300f, 150f), context.EventBus));
        Assert.True(pistol.LastShotDisabledLight);
        Assert.Equal(lights[0], pistol.LastShotEnd);
        Assert.False(context.AreLobbyLightsPowered);
    }

    [Fact]
    public void SuppressedPistol_WhenAimEqualsOrigin_FiresAlongFacingAngleWithoutNaN()
    {
        var eventBus = new GameEventBus();
        var pistol = new SuppressedPistol(initialRounds: 1, maxRange: 200f) { FacingDegrees = 0f };
        pistol.SetEnvironment(Array.Empty<RectangleBounds>(), Array.Empty<Vector2>());

        Assert.True(pistol.TryUse(new Vector2(50f, 50f), new Vector2(50f, 50f), eventBus));
        Assert.False(float.IsNaN(pistol.LastShotEnd.X));
        Assert.Equal(250f, pistol.LastShotEnd.X, FloatTolerance);
        Assert.Equal(50f, pistol.LastShotEnd.Y, FloatTolerance);
    }

    [Fact]
    public void PlayerSystemModule_WhenFirePistolPressed_FiresSuppressedPistolAndIgnoresGadgetKey()
    {
        using var context = new GameContext { PlayerPosition = new Vector2(100f, 100f) };
        var stubInput = new MutableStubInputProvider
        {
            NextCommand = new PlayerInputCommand(
                MoveDirection: Vector2.Zero,
                AimWorldPosition: new Vector2(220f, 100f),
                IsSneakToggled: false,
                IsSprintHeld: false,
                IsInteractPressed: false,
                IsUseGadgetPressed: true,
                IsInteractHeld: false,
                IsFirePistolPressed: false)
        };

        using var module = new PlayerSystemModule(stubInput);
        context.RegisterSystem(module);
        context.InitializeAll();

        module.Update(0.016f, context);
        Assert.Equal(SuppressedPistol.DefaultRounds, module.Pistol.RemainingCharges);

        stubInput.NextCommand = stubInput.NextCommand with
        {
            IsUseGadgetPressed = false,
            IsFirePistolPressed = true
        };
        module.Update(0.016f, context);
        Assert.Equal(SuppressedPistol.DefaultRounds - 1, module.Pistol.RemainingCharges);

        module.Init(context);
        Assert.Equal(SuppressedPistol.DefaultRounds, module.Pistol.RemainingCharges);
    }

    [Fact]
    public void SuppressedPistol_HitsLampEvenWhenLampOwnColliderIsInWalls()
    {
        using var context = new GameContext();
        context.InitializeAll();
        var lampCenter = new Vector2(84f, 344f);
        context.Walls.Add(new RectangleBounds(76.8f, 335.6f, 14.5f, 16.7f));

        var pistol = new SuppressedPistol(initialRounds: 2, maxRange: 400f);
        pistol.SetEnvironment(context.Walls, new[] { lampCenter });

        Assert.True(pistol.TryUse(new Vector2(220f, 344f), lampCenter, context.EventBus));
        Assert.True(pistol.LastShotDisabledLight);
        Assert.False(context.AreLobbyLightsPowered);
    }

    [Fact]
    public void ResolveLevelLightTargets_ParsesLampsFromAnyLevelJsonAndFuseBoxesDynamically()
    {
        string tempMapPath = Path.Combine(Path.GetTempPath(), $"shadowheist_pistol_test_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempMapPath, """
            {
              "obstacles": [
                { "kind": "sofa", "x": 100, "y": 100, "width": 40, "height": 80 },
                { "kind": "lamp", "x": 300, "y": 400, "width": 16, "height": 18 }
              ]
            }
            """);

            using var customLevelContext = new GameContext { SelectedMapPath = tempMapPath };
            customLevelContext.Interactables.Add(new StubInteractable("fusebox_custom", new Vector2(520f, 210f)));

            IReadOnlyList<Vector2> customTargets = SuppressedPistol.ResolveLevelLightTargets(customLevelContext);
            Assert.Equal(2, customTargets.Count);
            Assert.Contains(new Vector2(520f, 210f), customTargets);
            Assert.Contains(new Vector2(308f, 409f), customTargets);
        }
        finally
        {
            if (File.Exists(tempMapPath)) File.Delete(tempMapPath);
        }

        using var level1Context = new GameContext { SelectedMapPath = HeistConstants.DefaultMapPath };
        IReadOnlyList<Vector2> level1Targets = SuppressedPistol.ResolveLevelLightTargets(level1Context);
        Assert.Equal(2, level1Targets.Count);
    }

    [Fact]
    public void SuppressedPistol_DoesNotHitLampBeyondMaxRange()
    {
        using var context = new GameContext();
        context.InitializeAll();
        var lampBeyondRange = new Vector2(510f, 150f);

        var pistol = new SuppressedPistol(initialRounds: 1, maxRange: 400f);
        pistol.SetEnvironment(Array.Empty<RectangleBounds>(), new[] { lampBeyondRange });

        Assert.True(pistol.TryUse(new Vector2(100f, 150f), lampBeyondRange, context.EventBus));
        Assert.False(pistol.LastShotDisabledLight);
        Assert.Equal(500f, pistol.LastShotEnd.X, FloatTolerance);
        Assert.True(context.AreLobbyLightsPowered);
    }

    [Fact]
    public void SuppressedPistol_WithZeroInitialRounds_CannotFireOrEmitNoiseAsIGadget()
    {
        var eventBus = new GameEventBus();
        bool emittedAny = false;
        eventBus.Subscribe<NoiseEmittedEvent>(_ => emittedAny = true);

        IGadget gadget = new SuppressedPistol(initialRounds: 0);

        Assert.Equal(0, gadget.RemainingCharges);
        Assert.False(gadget.TryUse(Vector2.Zero, new Vector2(100f, 0f), eventBus));
        Assert.Equal(0, gadget.RemainingCharges);
        Assert.False(emittedAny);
    }

    [Fact]
    public void SuppressedPistol_BlackoutReducesGuardVisionRange()
    {
        using var context = new GameContext { PlayerPosition = new Vector2(300f, 100f) };
        var guard = new Guard("g_blackout", new Vector2(100f, 100f), new[] { new Vector2(100f, 100f) }) { RotationDegrees = 0f };

        Assert.True(GuardSensorHelper.CanSeePlayer(guard, context));
        context.AreLobbyLightsPowered = false;
        Assert.False(GuardSensorHelper.CanSeePlayer(guard, context));
    }

    [Fact]
    public void SuppressedPistol_StunsGuardInLineOfSight_AndRespectsWalls()
    {
        using var context = new GameContext();
        var world = new WorldLightingModule();
        var guards = new GuardAiModule(world);
        var input = new MutableStubInputProvider();
        using var player = new PlayerSystemModule(input);
        context.RegisterSystem(world);
        context.RegisterSystem(player);
        context.RegisterSystem(guards);
        context.InitializeAll();

        Guard targetGuard = guards.Guards[0];
        targetGuard.Position = context.PlayerPosition + new Vector2(100f, 0f);
        targetGuard.Detection.Update(0.5f, isVisibleInCone: true, isInProximityCircle: false, distanceToPlayer: 100f, activeVisionRange: 235f, isPlayerSneaking: false);
        Assert.True(targetGuard.DetectionProgress > 0f);

        input.NextCommand = new PlayerInputCommand(Vector2.Zero, targetGuard.Position, false, false, false, false, IsFirePistolPressed: true);
        context.UpdateAll(0.016f);

        Assert.True(targetGuard.IsStunned);
        Assert.Equal(0f, targetGuard.DetectionProgress, FloatTolerance);

        input.NextCommand = default;
        Vector2 stunnedPos = targetGuard.Position;
        context.UpdateAll(0.5f);
        Assert.Equal(stunnedPos, targetGuard.Position);

        targetGuard.Update(Guard.DefaultStunDurationSeconds, context);
        Assert.False(targetGuard.IsStunned);

        Guard blockedGuard = guards.Guards[1];
        blockedGuard.Position = context.PlayerPosition + new Vector2(160f, 0f);
        context.Walls.Add(new RectangleBounds(context.PlayerPosition.X + 80f, context.PlayerPosition.Y - 40f, 20f, 80f));
        input.NextCommand = new PlayerInputCommand(Vector2.Zero, blockedGuard.Position, false, false, false, false, IsFirePistolPressed: true);
        context.UpdateAll(0.016f);
        Assert.False(blockedGuard.IsStunned);
    }

    [Fact]
    public void SuppressedPistol_ShotAtLaserEmitter_DisablesOnlyTargetedLaser()
    {
        using var context = new GameContext();
        var world = new WorldLightingModule();
        var input = new MutableStubInputProvider();
        using var player = new PlayerSystemModule(input);
        context.RegisterSystem(world);
        context.RegisterSystem(player);
        context.InitializeAll();

        LaserTripwire hallLaser = Assert.Single(world.Lasers);
        Assert.True(hallLaser.IsActive);

        context.PlayerPosition = hallLaser.Origin + new Vector2(-120f, 0f);
        player.Init(context);
        input.NextCommand = new PlayerInputCommand(Vector2.Zero, hallLaser.Origin, false, false, false, false, IsFirePistolPressed: true);
        context.UpdateAll(0.016f);

        Assert.False(hallLaser.IsActive);
    }

    private sealed class StubInteractable(string id, Vector2 position) : IInteractable
    {
        public string Id { get; } = id;
        public Vector2 Position { get; } = position;
        public float InteractRadius => 50f;
        public string PromptText => string.Empty;
        public bool CanInteract(Vector2 playerPosition) => false;
        public void OnInteract(GameContext context, GameEventBus eventBus) { }
    }

    private sealed class MutableStubInputProvider : IInputProvider
    {
        public PlayerInputCommand NextCommand { get; set; }
        public PlayerInputCommand ReadInput() => NextCommand;
    }
}
