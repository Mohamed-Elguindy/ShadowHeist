using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.WorldLighting;

namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// 2D walkability grid constructed from world-space wall bounds (Ticket #14 — Hatem).
/// </summary>
public sealed class GridGraph
{
    public const float DefaultCellSize = 32f;
    public const float DefaultMapWidth = 1280f;
    public const float DefaultMapHeight = 768f;
    public const float DefaultClearance = CollisionHelper.DefaultActorRadius;

    private const int MaxSearchRadius = 6;
    private const float CellCenterOffset = 0.5f;

    private static readonly GridCoord[] CardinalDirections =
    {
        new(1, 0),
        new(-1, 0),
        new(0, 1),
        new(0, -1)
    };

    private readonly IReadOnlyList<RectangleBounds> _walls;
    private readonly bool[,] _walkable;

    public int Columns { get; }
    public int Rows { get; }
    public float CellSize { get; }
    internal IReadOnlyList<RectangleBounds> Walls => _walls;

    public GridGraph(
        IReadOnlyList<RectangleBounds> walls,
        float cellSize = DefaultCellSize,
        float mapWidth = DefaultMapWidth,
        float mapHeight = DefaultMapHeight,
        float clearance = DefaultClearance)
    {
        if (cellSize <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be positive.");
        }

        _walls = walls;
        CellSize = cellSize;
        Columns = Math.Max(1, (int)MathF.Ceiling(mapWidth / cellSize));
        Rows = Math.Max(1, (int)MathF.Ceiling(mapHeight / cellSize));
        _walkable = new bool[Columns, Rows];

        BuildWalkabilityGrid(walls, clearance);
    }

    public bool IsInBounds(GridCoord coord) =>
        coord.Col >= 0 && coord.Col < Columns && coord.Row >= 0 && coord.Row < Rows;

    public bool IsWalkable(GridCoord coord) =>
        IsInBounds(coord) && _walkable[coord.Col, coord.Row];

    public GridCoord WorldToGrid(Vector2 worldPosition)
    {
        int col = Math.Clamp((int)(worldPosition.X / CellSize), 0, Columns - 1);
        int row = Math.Clamp((int)(worldPosition.Y / CellSize), 0, Rows - 1);
        return new GridCoord(col, row);
    }

    public Vector2 GridToWorld(GridCoord coord) =>
        new((coord.Col + CellCenterOffset) * CellSize, (coord.Row + CellCenterOffset) * CellSize);

    public GridCoord FindNearestWalkable(GridCoord origin)
    {
        if (IsWalkable(origin)) return origin;

        for (int radius = 1; radius <= MaxSearchRadius; radius++)
        {
            if (TryFindWalkableAtRadius(origin, radius, worldAnchor: null, requireLineOfSight: false, out GridCoord found))
            {
                return found;
            }
        }

        return origin;
    }

    public GridCoord FindNearestWalkableWithLineOfSight(Vector2 worldPos)
    {
        GridCoord origin = WorldToGrid(worldPos);
        if (IsWalkable(origin) && HasLineOfSight(worldPos, GridToWorld(origin))) return origin;

        for (int radius = 1; radius <= MaxSearchRadius; radius++)
        {
            if (TryFindWalkableAtRadius(origin, radius, worldPos, requireLineOfSight: true, out GridCoord found))
            {
                return found;
            }
        }

        return FindNearestWalkable(origin);
    }

    public IEnumerable<GridCoord> GetWalkableNeighbors(GridCoord coord)
    {
        foreach (var direction in CardinalDirections)
        {
            var neighbor = new GridCoord(coord.Col + direction.Col, coord.Row + direction.Row);
            if (IsWalkable(neighbor)) yield return neighbor;
        }
    }

    internal bool HasLineOfSight(Vector2 origin, Vector2 target) =>
        _walls.Count == 0 || CollisionHelper.HasLineOfSight(origin, target, _walls);

    private void BuildWalkabilityGrid(IReadOnlyList<RectangleBounds> walls, float clearance)
    {
        for (int col = 0; col < Columns; col++)
        {
            for (int row = 0; row < Rows; row++)
            {
                _walkable[col, row] = !OverlapsAnyWall(GridToWorld(new GridCoord(col, row)), walls, clearance);
            }
        }
    }

    private static bool OverlapsAnyWall(Vector2 point, IReadOnlyList<RectangleBounds> walls, float clearance)
    {
        foreach (var wall in walls)
        {
            if (point.X >= wall.X - clearance &&
                point.X <= wall.X + wall.Width + clearance &&
                point.Y >= wall.Y - clearance &&
                point.Y <= wall.Y + wall.Height + clearance)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryFindWalkableAtRadius(
        GridCoord origin,
        int radius,
        Vector2? worldAnchor,
        bool requireLineOfSight,
        out GridCoord result)
    {
        result = origin;
        float bestDistanceSq = float.MaxValue;
        bool foundAny = false;

        for (int columnOffset = -radius; columnOffset <= radius; columnOffset++)
        {
            for (int rowOffset = -radius; rowOffset <= radius; rowOffset++)
            {
                if (Math.Abs(columnOffset) != radius && Math.Abs(rowOffset) != radius) continue;

                var candidate = new GridCoord(origin.Col + columnOffset, origin.Row + rowOffset);
                if (!IsWalkable(candidate)) continue;

                if (!requireLineOfSight || worldAnchor is not Vector2 anchor)
                {
                    result = candidate;
                    return true;
                }

                Vector2 center = GridToWorld(candidate);
                if (!HasLineOfSight(anchor, center)) continue;

                float distSq = Vector2.DistanceSquared(anchor, center);
                if (distSq < bestDistanceSq)
                {
                    bestDistanceSq = distSq;
                    result = candidate;
                    foundAny = true;
                }
            }
        }

        return foundAny;
    }
}
