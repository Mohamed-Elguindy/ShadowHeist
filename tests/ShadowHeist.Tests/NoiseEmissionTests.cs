using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.PlayerSystem;
using Xunit;

namespace ShadowHeist.Tests;

public sealed class NoiseEmissionTests
{
    private static PlayerInputCommand CreateInputCommand(Vector2 moveDir, bool isSneak = false, bool isSprint = false) =>
        new(
            MoveDirection: moveDir,
            AimWorldPosition: Vector2.Zero,
            IsSneakToggled: isSneak,
            IsSprintHeld: isSprint,
            IsInteractPressed: false,
            IsUseGadgetPressed: false
        );

    [Fact]
    public void Player_EmitsLoudNoise_WhenSprinting()
    {
        // Arrange
        var player = new Player(new Vector2(100f, 100f));
        var bus = new GameEventBus();
        NoiseEmittedEvent? capturedEvent = null;
        bus.Subscribe<NoiseEmittedEvent>(evt => capturedEvent = evt);

        var sprintInput = CreateInputCommand(moveDir: new Vector2(1f, 0f), isSprint: true);

        // Act
        player.Update(sprintInput, 0.5f, Array.Empty<RectangleBounds>(), bus);

        // Assert
        Assert.NotNull(capturedEvent);
        Assert.Equal(220f, capturedEvent.Value.Radius);
        Assert.Contains("Sprint", capturedEvent.Value.SourceName);
    }

    [Fact]
    public void Player_EmitsNoNoise_WhenSneaking()
    {
        // Arrange
        var player = new Player(new Vector2(100f, 100f));
        var bus = new GameEventBus();
        NoiseEmittedEvent? capturedEvent = null;
        bus.Subscribe<NoiseEmittedEvent>(evt => capturedEvent = evt);

        var sneakInput = CreateInputCommand(moveDir: new Vector2(1f, 0f), isSneak: true);

        // Act
        player.Update(sneakInput, 0.5f, Array.Empty<RectangleBounds>(), bus);

        // Assert
        Assert.Null(capturedEvent);
    }

    [Fact]
    public void Player_EmitsNoNoise_WhenStandingStill()
    {
        // Arrange
        var player = new Player(new Vector2(100f, 100f));
        var bus = new GameEventBus();
        NoiseEmittedEvent? capturedEvent = null;
        bus.Subscribe<NoiseEmittedEvent>(evt => capturedEvent = evt);

        var idleInput = CreateInputCommand(moveDir: Vector2.Zero);

        // Act
        player.Update(idleInput, 0.5f, Array.Empty<RectangleBounds>(), bus);

        // Assert
        Assert.Null(capturedEvent);
    }

    [Fact]
    public void Player_MaintainsStepCadence_AcrossBriefInputPauses()
    {
        var player = new Player(new Vector2(100f, 100f));
        var bus = new GameEventBus();
        int stepCount = 0;
        bus.Subscribe<NoiseEmittedEvent>(_ => stepCount++);

        var walkInput = CreateInputCommand(moveDir: new Vector2(1f, 0f));
        var idleInput = CreateInputCommand(moveDir: Vector2.Zero);

        player.Update(walkInput, 0.05f, Array.Empty<RectangleBounds>(), bus);
        Assert.Equal(1, stepCount);

        player.Update(idleInput, 0.05f, Array.Empty<RectangleBounds>(), bus);
        player.Update(walkInput, 0.05f, Array.Empty<RectangleBounds>(), bus);

        Assert.Equal(1, stepCount);
    }

    [Fact]
    public void Player_EmitsWalkRadiusOnMove_AndRepeatedCadenceOverTime()
    {
        var player = new Player(new Vector2(100f, 100f));
        var bus = new GameEventBus();
        var events = new List<NoiseEmittedEvent>();
        bus.Subscribe<NoiseEmittedEvent>(evt => events.Add(evt));

        var walkInput = CreateInputCommand(moveDir: new Vector2(1f, 0f));

        player.Update(walkInput, 0.1f, Array.Empty<RectangleBounds>(), bus);
        player.Update(walkInput, 0.45f, Array.Empty<RectangleBounds>(), bus);

        Assert.Equal(2, events.Count);
        Assert.All(events, evt =>
        {
            Assert.Equal(80f, evt.Radius);
            Assert.Equal(NoiseCategory.Player, evt.Category);
            Assert.Equal("PlayerFootstep:Walk", evt.SourceName);
        });
    }

    [Fact]
    public void Player_SprintNoiseExceedsWalkRadius_WhileSneakLeavesSoundMeterAtZero()
    {
        var player = new Player(new Vector2(100f, 100f));
        var bus = new GameEventBus();
        var soundMeter = new ShadowHeist.HeistWorld.UI.SoundMeter(bus);
        var captured = new List<NoiseEmittedEvent>();
        bus.Subscribe<NoiseEmittedEvent>(evt => captured.Add(evt));

        player.Update(CreateInputCommand(moveDir: Vector2.UnitX, isSneak: true), 0.5f, Array.Empty<RectangleBounds>(), bus);
        soundMeter.Update(0.1f);
        Assert.Empty(captured);
        Assert.Equal(0f, soundMeter.Level);

        player.Update(CreateInputCommand(moveDir: Vector2.UnitX, isSprint: true), 0.1f, Array.Empty<RectangleBounds>(), bus);
        soundMeter.Update(0.1f);
        Assert.Single(captured);
        Assert.Equal(220f, captured[0].Radius);
        Assert.Equal("PlayerFootstep:Sprint", captured[0].SourceName);
        Assert.True(soundMeter.Level > 0f);
    }
}

