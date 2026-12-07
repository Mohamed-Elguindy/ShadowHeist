using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Rendering3D;

namespace ShadowHeist.WorldLighting.Rendering;

/// <summary>
/// Centralizes level-specific 3D zone bounds, decor visibility, furniture layout, and warm lamp positions.
/// </summary>
public sealed record LevelVisualProfile(
    bool ShowBankDecor,
    RectangleBounds VaultFloorZone,
    RectangleBounds? SecondarySlateZone,
    RectangleBounds VaultShadowZone,
    IReadOnlyList<Vector2> PillarPositions,
    IReadOnlyList<FurnitureSpec> Furniture,
    IReadOnlyList<Vector2> WarmLampPositions)
{
    private const string PenthouseIdToken = "level2_penthouse";

    private static readonly RectangleBounds BankVaultBounds = new(
        Viewport3DConfig.VaultZoneMin.X,
        Viewport3DConfig.VaultZoneMin.Y,
        Viewport3DConfig.VaultZoneMax.X - Viewport3DConfig.VaultZoneMin.X,
        Viewport3DConfig.VaultZoneMax.Y - Viewport3DConfig.VaultZoneMin.Y);

    private static readonly Vector2[] BankPillarLocations =
    [
        new(336f, 176f),
        new(336f, 400f),
        new(944f, 176f),
        new(944f, 400f)
    ];

    private static readonly RectangleBounds PenthouseVaultTileZone = new(768f, 0f, 512f, 512f);
    private static readonly RectangleBounds PenthouseGalleryTileZone = new(256f, 0f, 512f, 512f);
    private static readonly RectangleBounds PenthouseVaultRoomBounds = new(860f, 32f, 388f, 368f);

    public static LevelVisualProfile Bank { get; } = CreateBankProfile();
    public static LevelVisualProfile Penthouse { get; } = CreatePenthouseProfile();

    public static LevelVisualProfile Resolve(string? mapPath, LevelMapData? mapData)
    {
        bool isPenthouse = (!string.IsNullOrWhiteSpace(mapPath) &&
                            mapPath.Contains(PenthouseIdToken, StringComparison.OrdinalIgnoreCase)) ||
                           (mapData?.LevelName.Contains("Penthouse", StringComparison.OrdinalIgnoreCase) ?? false);
        return isPenthouse ? Penthouse : Bank;
    }

    private static LevelVisualProfile CreateBankProfile() =>
        new(
            ShowBankDecor: true,
            VaultFloorZone: BankVaultBounds,
            SecondarySlateZone: null,
            VaultShadowZone: BankVaultBounds,
            PillarPositions: BankPillarLocations,
            Furniture: BankFurnitureLayout.LobbyFurniture,
            WarmLampPositions: ExtractLampPositions(BankFurnitureLayout.LobbyFurniture));

    private static LevelVisualProfile CreatePenthouseProfile() =>
        new(
            ShowBankDecor: false,
            VaultFloorZone: PenthouseVaultTileZone,
            SecondarySlateZone: PenthouseGalleryTileZone,
            VaultShadowZone: PenthouseVaultRoomBounds,
            PillarPositions: Array.Empty<Vector2>(),
            Furniture: BankFurnitureLayout.PenthouseFurniture,
            WarmLampPositions: ExtractLampPositions(BankFurnitureLayout.PenthouseFurniture));

    private static IReadOnlyList<Vector2> ExtractLampPositions(IReadOnlyList<FurnitureSpec> furniture) =>
        furniture.Where(spec => spec.EmitsWarmGlow).Select(spec => spec.Position).ToArray();
}
