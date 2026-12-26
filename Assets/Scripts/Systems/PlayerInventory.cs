using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家身上帶的礦物。由 GameManager 持有，不需要自己掛。
/// </summary>
public class PlayerInventory : MonoBehaviour
{
    private readonly Dictionary<OreData, int> ores = new Dictionary<OreData, int>();

    public event Action Changed;

    public int TotalCount { get; private set; }

    public IEnumerable<KeyValuePair<OreData, int>> Items
    {
        get { return ores; }
    }

    public void Add(OreData ore, int amount)
    {
        if (ore == null || amount <= 0)
            return;

        int current;
        ores.TryGetValue(ore, out current);
        ores[ore] = current + amount;
        TotalCount += amount;
        RaiseChanged();
    }

    public int Count(OreData ore)
    {
        int current;
        if (ore != null && ores.TryGetValue(ore, out current))
            return current;

        return 0;
    }

    public bool TryRemove(OreData ore, int amount)
    {
        if (ore == null || amount <= 0 || Count(ore) < amount)
            return false;

        int remaining = ores[ore] - amount;
        if (remaining <= 0)
            ores.Remove(ore);
        else
            ores[ore] = remaining;

        TotalCount -= amount;
        RaiseChanged();
        return true;
    }

    public int GetTotalValue()
    {
        long total = 0;
        foreach (KeyValuePair<OreData, int> pair in ores)
            total += (long)pair.Key.SellPrice * pair.Value;

        return (int)Math.Min(int.MaxValue, total);
    }

    /// <summary>清空並回傳這些礦物的總價值。</summary>
    public int TakeAll()
    {
        int value = GetTotalValue();
        Clear();
        return value;
    }

    public void Clear()
    {
        if (TotalCount == 0)
            return;

        ores.Clear();
        TotalCount = 0;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (Changed != null)
            Changed();
    }
}
