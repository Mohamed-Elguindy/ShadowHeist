using System.Numerics;
using ShadowHeist.Core;

namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// 2D walkability grid constructed from world-space wall bounds (Ticket #14 — Hatem).
/// </summary>
public sealed class GridGraph
{
    public const float DefaultCellSize = 32f;
    public const float DefaultMapWidth = 1280f;
    public const float DefaultMapHeight = 768f;
    public const float DefaultClearance = 12f;

    private const int MaxSearchRadius = 6;
    private const float CellCenterOffset = 0.5f;
    private const float CardinalStepCost = 1f;
    private const float DiagonalStepCost = 1.41421356f;

    private static readonly GridCoord[] CardinalDirections =
    {
        new(1, 0),
        new(-1, 0),
        new(0, 1),
        new(0, -1)
    };

    private static readonly GridCoord[] DiagonalDirections =
    {
        new(1, 1),
        new(1, -1),
        new(-1, 1),
        new(-1, -1)
    };

    private readonly bool[,] _walkable;

    public int Columns { get; }
    public int Rows { get; }
    public float CellSize { get; }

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
        if (IsWalkable(origin))
        {
            return origin;
        }

        for (int radius = 1; radius <= MaxSearchRadius; radius++)
        {
            if (TryFindWalkableAtRadius(origin, radius, out var found))
            {
                return found;
            }
        }

        return origin;
    }

    public IEnumerable<GridCoord> GetWalkableNeighbors(GridCoord coord)
    {
        foreach (var direction in CardinalDirections)
        {
            var neighbor = new GridCoord(coord.Col + direction.Col, coord.Row + direction.Row);
            if (IsWalkable(neighbor))
            {
                yield return neighbor;
            }
        }
    }

    /// <summary>
    /// Returns 8-connected neighbors (cardinal + diagonal) with corner-cutting prevented.
    /// </summary>
    public IEnumerable<(GridCoord Coord, float StepCost)> GetWalkableNeighbors8(GridCoord coord)
    {
        foreach (var direction in CardinalDirections)
        {
            var neighbor = new GridCoord(coord.Col + direction.Col, coord.Row + direction.Row);
            if (IsWalkable(neighbor))
            {
                yield return (neighbor, CardinalStepCost);
            }
        }

        foreach (var direction in DiagonalDirections)
        {
            var neighbor = new GridCoord(coord.Col + direction.Col, coord.Row + direction.Row);
            var horizontalClear = new GridCoord(coord.Col + direction.Col, coord.Row);
            var verticalClear = new GridCoord(coord.Col, coord.Row + direction.Row);
            if (IsWalkable(neighbor) && IsWalkable(horizontalClear) && IsWalkable(verticalClear))
            {
                yield return (neighbor, DiagonalStepCost);
            }
        }
    }

    /// <summary>
    /// Checks supercover grid line-of-sight between two cells so Theta* shortcuts never graze or clip wall corners.
    /// </summary>
    public bool HasLineOfSight(GridCoord from, GridCoord to)
    {
        if (!IsWalkable(from) || !IsWalkable(to))
        {
            return false;
        }

        int col = from.Col;
        int row = from.Row;
        int dCol = Math.Abs(to.Col - from.Col);
        int dRow = Math.Abs(to.Row - from.Row);
        int stepCol = to.Col > from.Col ? 1 : -1;
        int stepRow = to.Row > from.Row ? 1 : -1;
        int error = dCol - dRow;
        int steps = dCol + dRow;

        for (int i = 0; i < steps; i++)
        {
            int twiceError = error * 2;
            bool stepInCol = twiceError > -dRow;
            bool stepInRow = twiceError < dCol;

            if (stepInCol && stepInRow)
            {
                if (!IsWalkable(new GridCoord(col + stepCol, row)) ||
                    !IsWalkable(new GridCoord(col, row + stepRow)))
                {
                    return false;
                }
            }

            if (stepInCol)
            {
                error -= dRow;
                col += stepCol;
            }

            if (stepInRow)
            {
                error += dCol;
                row += stepRow;
            }

            if (!IsWalkable(new GridCoord(col, row)))
            {
                return false;
            }
        }

        return true;
    }

    private void BuildWalkabilityGrid(IReadOnlyList<RectangleBounds> walls, float clearance)
    {
        for (int col = 0; col < Columns; col++)
        {
            for (int row = 0; row < Rows; row++)
            {
                Vector2 center = GridToWorld(new GridCoord(col, row));
                _walkable[col, row] = !OverlapsAnyWall(center, walls, clearance);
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

    private bool TryFindWalkableAtRadius(GridCoord origin, int radius, out GridCoord result)
    {
        for (int columnOffset = -radius; columnOffset <= radius; columnOffset++)
        {
            for (int rowOffset = -radius; rowOffset <= radius; rowOffset++)
            {
                if (Math.Abs(columnOffset) == radius || Math.Abs(rowOffset) == radius)
                {
                    var candidate = new GridCoord(origin.Col + columnOffset, origin.Row + rowOffset);
                    if (IsWalkable(candidate))
                    {
                        result = candidate;
                        return true;
                    }
                }
            }
        }

        result = origin;
        return false;
    }
}
