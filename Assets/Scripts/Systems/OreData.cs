using UnityEngine;

/// <summary>
/// 礦物資料。在 Project 視窗按右鍵 Create → MineVR → Ore Data 建立（例如：煤、鐵、金、鑽石）。
/// </summary>
[CreateAssetMenu(fileName = "NewOre", menuName = "MineVR/Ore Data")]
public class OreData : ScriptableObject
{
    [SerializeField] private string displayName = "礦石";
    [SerializeField] private int sellPrice = 10;

    [SerializeField] private bool scannerTarget;
    public bool ScannerTarget => scannerTarget;

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? name : displayName; }
    }

    public int SellPrice
    {
        get { return sellPrice; }
    }
}
