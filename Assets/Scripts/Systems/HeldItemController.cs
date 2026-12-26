using System;
using System.Collections.Generic;
using UnityEngine;

public class HeldItemController : MonoBehaviour
{
    public enum Item
    {
        Pickaxe,
        Antidote,
        Oxygen,
        Dynamite,
        Scanner,
        EmergencyReturn
    }

    [Serializable]
    private class ItemPrefab
    {
        public Item item;
        public GameObject prefab;
    }

    [SerializeField] private Item startingItem = Item.Pickaxe;
    [SerializeField] private List<ItemPrefab> itemPrefabs = new();

    public Item CurrentItem { get; private set; }

    private readonly Dictionary<Item, GameObject> prefabs = new();
    private readonly Dictionary<Item, GameObject> instances = new();

    private void Awake()
    {
        foreach (ItemPrefab entry in itemPrefabs)
        {
            if (entry == null || entry.prefab == null)
            {
                Debug.LogError("HeldItemController 有道具尚未指定 Prefab。", this);
                continue;
            }

            if (prefabs.ContainsKey(entry.item))
            {
                Debug.LogError($"HeldItemController 重複設定了 {entry.item}。", this);
                continue;
            }

            prefabs.Add(entry.item, entry.prefab);
        }

        if (!Equip(startingItem))
            Debug.LogError($"找不到起始道具 {startingItem} 的 Prefab。", this);
    }

    public bool Equip(Item item)
    {
        if (!prefabs.TryGetValue(item, out GameObject prefab))
            return false;

        if (!instances.TryGetValue(item, out GameObject instance) || instance == null)
        {
            instance = Instantiate(prefab, transform, false);
            instances[item] = instance;
        }

        foreach (var entry in instances)
            if (entry.Value != null)
                entry.Value.SetActive(entry.Key == item);

        CurrentItem = item;
        return true;
    }
}