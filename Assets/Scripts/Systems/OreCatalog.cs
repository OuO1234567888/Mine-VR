using UnityEngine;

// Keep references to the same assets used by pickups, crafting and deliveries.
public sealed class OreCatalog : ScriptableObject
{
    public OreData[] ores;
}
