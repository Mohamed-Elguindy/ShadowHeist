namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// Five selectable graph search algorithms for live AI pathfinding comparison and visualization.
/// </summary>
public enum SearchAlgorithm
{
    Bfs,
    Dijkstra,
    GreedyBestFirst,
    AStar,
    ThetaStar
}

/// <summary>
/// Display labels, mathematical descriptions, and cycling helpers for SearchAlgorithm.
/// </summary>
public static class SearchAlgorithmMetadata
{
    private static readonly SearchAlgorithm[] OrderedAlgorithms =
    {
        SearchAlgorithm.Bfs,
        SearchAlgorithm.Dijkstra,
        SearchAlgorithm.GreedyBestFirst,
        SearchAlgorithm.AStar,
        SearchAlgorithm.ThetaStar
    };

    public static IReadOnlyList<SearchAlgorithm> All => OrderedAlgorithms;

    public static string GetDisplayName(this SearchAlgorithm algorithm) => algorithm switch
    {
        SearchAlgorithm.Bfs => "BFS (4-Dir)",
        SearchAlgorithm.Dijkstra => "Dijkstra (8-Dir)",
        SearchAlgorithm.GreedyBestFirst => "Greedy Best-First",
        SearchAlgorithm.AStar => "A* (8-Dir Octile)",
        SearchAlgorithm.ThetaStar => "Theta* (Any-Angle)",
        _ => algorithm.ToString()
    };

    public static string GetFormulaTag(this SearchAlgorithm algorithm) => algorithm switch
    {
        SearchAlgorithm.Bfs => "FIFO Queue | Unweighted",
        SearchAlgorithm.Dijkstra => "f(n) = g(n) | h = 0",
        SearchAlgorithm.GreedyBestFirst => "f(n) = h(n) | Non-optimal",
        SearchAlgorithm.AStar => "f(n) = g + h (Octile)",
        SearchAlgorithm.ThetaStar => "f(n) = g + h + LOS Shortcut",
        _ => string.Empty
    };

    public static SearchAlgorithm Next(this SearchAlgorithm algorithm)
    {
        int index = Array.IndexOf(OrderedAlgorithms, algorithm);
        return index < 0
            ? SearchAlgorithm.AStar
            : OrderedAlgorithms[(index + 1) % OrderedAlgorithms.Length];
    }
}
