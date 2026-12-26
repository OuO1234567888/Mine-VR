using System.Collections.Generic;
using UnityEngine;

public partial class Minable
{
    // Keyed by the stone cell occupied by the concealed ore. Keep its stone mesh
    // and collider until the player breaks the cover, including on stepped slopes.
    private readonly Dictionary<Vector3Int, Minable> buried = new Dictionary<Vector3Int, Minable>();
    private OreData mineral;
    public OreData Mineral
    {
        get
        {
            if (mineral == null && dropPrefab != null) mineral = dropPrefab.GetComponent<OrePickup>()?.Ore;
            return mineral;
        }
    }
    public int BuriedCount => buried.Count;

    public static void BuryMinerals(LevelController level)
    {
        var all = Object.FindObjectsByType<Minable>();
        var visit = level.Visit;
        var random = new System.Random(visit.seed);
        var chunks = new Dictionary<Vector2Int, Minable>();
        var ores = new List<Minable>();
        Transform tunnel = null;
        foreach (var part in all)
        {
            if (part.gameObject.scene != level.gameObject.scene || !part.voxelChunkMode) continue;
            if (tunnel == null) tunnel = part.transform.parent;
            if (part.transform.parent != tunnel) continue;
            foreach (var p in part.remainingVoxels)
                chunks[new Vector2Int(Mathf.FloorToInt(p.x / 8f), Mathf.FloorToInt(p.z / 8f))] = part;
        }
        if (chunks.Count == 0) return;
        foreach (var item in all)
            if (!item.voxelChunkMode && item.transform.parent == tunnel && item.Mineral != null)
                ores.Add(item);
        if (ores.Count == 0) return;

        // The generator cuts holes for ore prefabs. Restore those cells in the
        // production mines. The tutorial samples were placed above an intact floor.
        var changed = new HashSet<Minable>();
        if (level.LevelIndex != 1)
        {
            foreach (var ore in ores)
            {
                Vector3Int cell = Vector3Int.FloorToInt(ore.transform.localPosition);
                var key = new Vector2Int(Mathf.FloorToInt(cell.x / 8f), Mathf.FloorToInt(cell.z / 8f));
                if (!chunks.TryGetValue(key, out var stone) || !stone.remainingVoxels.Add(cell)) continue;
                changed.Add(stone);
            }
        }

        var sites = new List<(Minable stone, Vector3Int cell)>();
        foreach (var stone in new HashSet<Minable>(chunks.Values))
        {
            foreach (var cell in stone.remainingVoxels)
                if (stone.remainingVoxels.Contains(cell + Vector3Int.up) &&
                    !stone.remainingVoxels.Contains(cell + 2 * Vector3Int.up))
                    sites.Add((stone, cell));
        }
        if (sites.Count < ores.Count)
        {
            Debug.LogWarning("覆岩不足，保留原始礦石配置。", level);
            foreach (var stone in changed) stone.InitializeVoxelState();
            return;
        }
        foreach (var stone in changed) stone.RebuildVoxelMesh();

        // Unity object discovery and hash iteration order can change across launches.
        sites.Sort((a,b) => CompareCell(a.cell, b.cell));
        ores.Sort((a,b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
        Vector3Int[] plan = null;
        if (visit.layout == 1 && level.LevelIndex > 1)
        {
            var deep = new HashSet<Vector3Int>();
            foreach (var site in sites)
                if (site.stone.remainingVoxels.Contains(site.cell + Vector3Int.down)) deep.Add(site.cell);
            plan = PlanVeins(level.LevelIndex, visit.seed, sites.ConvertAll(s => s.cell), deep,
                ores.ConvertAll(o => o.Mineral.name).ToArray());
        }

        var mineralChunks = new HashSet<Minable>();

        for (int i = 0; i < ores.Count; i++)
        {
            Vector3Int cell;
            if (plan == null)
            {
                int pick = random.Next(i, sites.Count);
                (sites[i], sites[pick]) = (sites[pick], sites[i]);
                cell = sites[i].cell;
            }
            else cell = plan[i];
            var stone = chunks[new Vector2Int(Mathf.FloorToInt(cell.x / 8f), Mathf.FloorToInt(cell.z / 8f))];
            var ore = ores[i];
            ore.gameObject.SetActive(false);
            ore.transform.position = stone.CenterOf(cell);
            stone.remainingVoxels.Remove(cell);
            stone.buried.Add(cell, ore);
            ore.oreIndex = i;
            ore.visit = visit;
            ore.gameObject.SetActive(true);
            mineralChunks.Add(stone);
        }
        foreach (var stone in mineralChunks) stone.RebuildVoxelMesh();
        foreach (var stone in chunks.Values) stone.visit = visit;
        RestoreVisit(visit, chunks, ores);
    }

    public void AppendMist(List<Vector3> vertices, List<int> indices)
    {
        var matrix = transform.localToWorldMatrix;
        foreach (var cell in remainingVoxels)
        {
            if (remainingVoxels.Contains(cell + Vector3Int.up)) continue;
            var origin = (Vector3)cell + Vector3.up;
            for (int layer = 0; layer < 2; layer++)
            {
                var corner = origin + Vector3.up * (.10f + .19f * layer);
                int i = vertices.Count;
                vertices.Add(matrix.MultiplyPoint3x4(corner * voxelSize));
                vertices.Add(matrix.MultiplyPoint3x4((corner + Vector3.forward) * voxelSize));
                vertices.Add(matrix.MultiplyPoint3x4((corner + Vector3.forward + Vector3.right) * voxelSize));
                vertices.Add(matrix.MultiplyPoint3x4((corner + Vector3.right) * voxelSize));
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
                indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
            }
        }
    }

    private Vector3 CenterOf(Vector3Int cell) =>
        transform.TransformPoint(((Vector3)cell + Vector3.one * .5f) * voxelSize);

    private void Reveal(Vector3Int broken)
    {
        // A player can also chip the side of a deposit from a neighboring hole.
        Vector3Int cell = buried.ContainsKey(broken) ? broken : broken + Vector3Int.down;
        if (!buried.TryGetValue(cell, out var ore)) return;

        buried.Remove(cell);
        remainingVoxels.Remove(cell);
        voxelHealth.Remove(cell);

        // The buried ore may have been destroyed by another system.
        if (ore == null) return;

        ore.gameObject.SetActive(true);
    }

    public static bool Blast(Vector3 origin)
    {
        var targets = new List<(Minable stone, Vector3 point, float distance)>();
        foreach (var stone in Object.FindObjectsByType<Minable>())
        {
            foreach (var cell in stone.buried.Keys)
            {
                int depth = stone.remainingVoxels.Contains(cell + 2 * Vector3Int.up) ? 2 : 1;
                var point = stone.CenterOf(cell + depth * Vector3Int.up);
                float distance = (point - origin).sqrMagnitude;
                if (distance <= 16) targets.Add((stone, point, distance));
            }
        }
        targets.Sort((a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < Mathf.Min(3, targets.Count); i++)
        {
            var target = targets[i];
            target.stone.Hit(target.stone.maxHealth, target.point, Vector3.up);
        }
        return targets.Count > 0;
    }

    public bool ClosestCover(Vector3 origin, OreData wanted, ref float best, ref Vector3 point, ref int layers,
        bool rareOnly = false)
    {
        bool found = false;
        if (buried.Count == 0) return false;
        var toWorld = transform.localToWorldMatrix;
        foreach (var pair in buried)
        {
            if (wanted != null && pair.Value.Mineral != wanted) continue;
            if (rareOnly && !pair.Value.Mineral.ScannerTarget) continue;
            int depth = remainingVoxels.Contains(pair.Key + 2 * Vector3Int.up) ? 2 : 1;
            Vector3 cover = toWorld.MultiplyPoint3x4(((Vector3)pair.Key + new Vector3(.5f, depth + .5f, .5f)) * voxelSize);
            float distance = (cover - origin).sqrMagnitude;
            if (distance >= best) continue;
            layers = depth;
            point = cover;
            best = distance;
            found = true;
        }
        return found;
    }
}
