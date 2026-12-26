using System.Collections.Generic;
using UnityEngine;

public partial class Minable
{
    private Visit visit;
    private int oreIndex;

    // Only changed cells are serialized. Ore indices refer to the sorted authored hierarchy.
    [System.Serializable]
    public class Visit
    {
        public int seed;
        // Missing in batch 9 saves. Zero preserves the original one-layer shuffle.
        public int layout;

        // Short-lived direction hint, never written into the save.
        [System.NonSerialized] public Minable exposedSample;
        [System.NonSerialized] public OrePickup trainingDrop;
        [System.NonSerialized] private Vector3 signal;
        [System.NonSerialized] private OreData signalOre;
        [System.NonSerialized] private float signalUntil;

        public void Trace(Vector3 point, OreData ore)
        {
            if (layout != 1) return;
            signal = point;
            signalOre = ore;
            signalUntil = Time.time + 8f;
        }

        public bool Follow(Vector3 player, OreData target, out Vector3 origin, out OreData ore)
        {
            origin = signal;
            ore = signalOre;
            return Time.time < signalUntil && signalOre != null && (target == null || target == signalOre) &&
                (signal - player).sqrMagnitude < 36f;
        }
        public List<StoneEdit> stones = new();
        public List<OreEdit> ores = new();
        public void RecordStone(Vector3Int cell, int hp)
        {
            var edit = stones.Find(s => s.cell == cell);
            if (edit == null) stones.Add(edit = new StoneEdit { cell = cell });
            edit.hp = hp;
        }
        public OreEdit RecordOre(int id, int hp)
        {
            var edit = ores.Find(o => o.id == id);
            if (edit == null) ores.Add(edit = new OreEdit { id = id });
            edit.hp = hp;
            return edit;
        }
    }

    [System.Serializable]
    public class StoneEdit { public Vector3Int cell; public int hp; }

    [System.Serializable]
    public class OreEdit
    {
        public int id, hp;
        public bool dropped;
        public Vector3 position;
    }

    private static int CompareCell(Vector3Int a, Vector3Int b)
    {
        if (a.x != b.x) return a.x.CompareTo(b.x);
        return a.y != b.y ? a.y.CompareTo(b.y) : a.z.CompareTo(b.z);
    }

    private void SpawnDrop(Vector3 position)
    {
        var item = Instantiate(dropPrefab, position, Quaternion.identity);
        if (visit == null || !item.TryGetComponent<OrePickup>(out var pickup)) return;
        var edit = visit.RecordOre(oreIndex, 0);
        edit.dropped = true;
        edit.position = position;
        pickup.Track(edit);
        if (GameManager.Instance.TrainingMine) visit.trainingDrop = pickup;
    }

    private static void RestoreVisit(Visit snapshot, Dictionary<Vector2Int, Minable> chunks, List<Minable> ores)
    {
        var dirty = new HashSet<Minable>();
        foreach (var edit in snapshot.stones)
        {
            var cell = edit.cell;
            var key = new Vector2Int(Mathf.FloorToInt(cell.x / 8f), Mathf.FloorToInt(cell.z / 8f));
            if (!chunks.TryGetValue(key, out var stone) || !stone.remainingVoxels.Contains(cell)) continue;
            if (edit.hp > 0)
            {
                stone.voxelHealth[cell] = edit.hp;
                continue;
            }
            stone.Reveal(cell);
            stone.remainingVoxels.Remove(cell);
            dirty.Add(stone);
        }
        foreach (var stone in dirty) stone.RebuildVoxelMesh();

        foreach (var edit in snapshot.ores)
        {
            if (edit.id < 0 || edit.id >= ores.Count) continue;
            var ore = ores[edit.id];
            if (!ore.gameObject.activeSelf) continue;
            if (edit.hp > 0) ore.health = edit.hp;
            else
            {
                ore.UnregisterDeposit();
                if (edit.dropped) ore.SpawnDrop(edit.position);
                ore.gameObject.SetActive(false);
                Destroy(ore.gameObject);
            }
        }
    }
}
