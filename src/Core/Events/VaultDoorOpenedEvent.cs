namespace ShadowHeist.Core.Events;

/// <summary>
/// Published when an unlocked vault door opens.
/// </summary>
public readonly record struct VaultDoorOpenedEvent(string DoorId);
