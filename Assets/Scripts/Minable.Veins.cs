using System.Collections.Generic;
using UnityEngine;

public partial class Minable
{
    // Layout 1. Keep the ore indices in the original sibling order for save edits.
    // Each candidate is the cell under one cover. A second layer is only used
    // where the tunnel actually contains another stone below that candidate.
    private static readonly Vector3Int[] Steps =
        { Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back };

    private static bool DeepVein(int level, string mineral, int vein)
    {
        if (mineral == "gold") return level == 4 || (level == 3 && vein > 0);
        if (mineral == "daimond" || mineral == "diamond" || mineral == "emerald") return true;
        if (mineral == "iron") return level == 4 && vein % 2 == 0;
        return level >= 3 && (mineral == "redstone" || mineral == "lapis lazuli");
    }

    public static Vector3Int[] PlanVeins(int level, int seed, List<Vector3Int> sortedSites,
        HashSet<Vector3Int> deepSites, string[] minerals)
    {
        var rng = new System.Random(seed);
        var groups = new SortedDictionary<string, List<int>>(System.StringComparer.Ordinal);
        for (int i = 0; i < minerals.Length; i++)
        {
            string key = minerals[i];
            if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new List<int>());
            group.Add(i);
        }

        var free = new Dictionary<Vector2Int, Vector3Int>();
        foreach (var site in sortedSites) free[new Vector2Int(site.x, site.z)] = site;
        var result = new Vector3Int[minerals.Length];
        var candidates = new List<Vector3Int>(sortedSites.Count);
        var frontier = new List<Vector3Int>(24);
        foreach (var group in groups)
        {
            int next = 0;
            for (int vein = 0; next < group.Value.Count; vein++)
            {
                bool deep = DeepVein(level, group.Key, vein);
                bool outer = level == 4 && deep;
                int size = level == 3 && group.Key == "gold" ? 5 : rng.Next(level, level + 2);
                int end = Mathf.Min(next + size, group.Value.Count);
                frontier.Clear();
                while (next < end)
                {
                    if (frontier.Count == 0)
                    {
                        // A new seed, or another pocket if the current ledge ran out.
                        candidates.Clear();
                        foreach (var site in sortedSites)
                        {
                            if (!free.ContainsKey(new Vector2Int(site.x, site.z))) continue;
                            if (deep && !deepSites.Contains(site)) continue;
                            if (outer && site.x * site.x + site.z * site.z < 16 * 16) continue;
                            candidates.Add(site);
                        }
                        if (candidates.Count == 0)
                        {
                            if (outer) { outer = false; continue; }
                            if (deep) { deep = false; continue; }
                            throw new System.InvalidOperationException("No free mineral column");
                        }
                        frontier.Add(candidates[rng.Next(candidates.Count)]);
                    }

                    int pick = rng.Next(frontier.Count);
                    var cell = frontier[pick];
                    frontier.RemoveAt(pick);
                    free.Remove(new Vector2Int(cell.x, cell.z));
                    result[group.Value[next++]] = deep ? cell + Vector3Int.down : cell;
                    foreach (var step in Steps)
                    {
                        var column = new Vector2Int(cell.x + step.x, cell.z + step.z);
                        if (free.TryGetValue(column, out var neighbor) &&
                            Mathf.Abs(neighbor.y - cell.y) <= 1 &&
                            (!deep || deepSites.Contains(neighbor)) && !frontier.Contains(neighbor))
                            frontier.Add(neighbor);
                    }
                }
            }
        }
        return result;
    }
}
