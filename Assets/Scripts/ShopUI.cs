using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class ShopUI : MonoBehaviour
{
    public static ShopUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel.activeSelf;
    [SerializeField] private GameObject panel;
    [SerializeField] private Canvas canvas;
    [SerializeField] private TMP_Text balance, inventory, equipment, receipt;
    [SerializeField] private Button sell, upgrade, close;
    public static bool ConsumesInput => IsOpen || (Instance != null && Instance.closedFrame == Time.frameCount);
    private int closedFrame = -1;
    private GameManager manager;

    private void Awake() { Instance = this; panel.SetActive(false); }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Open(bool equipmentFirst)
    {
        manager = GameManager.Instance;
        if (manager.State != GameState.Playing) return;
        manager.Pause();
        Camera view = Camera.main;
        bool stereo = view != null && view.stereoEnabled;
        canvas.renderMode = stereo ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        if (stereo) canvas.worldCamera = view;
        panel.SetActive(true);
        if (EventSystem.current == null && !panel.GetComponent<EventSystem>())
        {
            panel.AddComponent<EventSystem>();
            panel.AddComponent<InputSystemUIInputModule>();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        receipt.text = "";
        Refresh();
        Button first = equipmentFirst ? upgrade : sell;
        (first.interactable ? first : close).Select();
    }

    private void Update()
    {
        if (IsOpen && ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))) Close();
    }

    private void Refresh()
    {
        var bag = manager.Inventory;
        var rows = new StringBuilder();
        foreach (var item in bag.Items)
            rows.AppendLine($"{item.Key.DisplayName}　×{item.Value}　／　單價 ${item.Key.SellPrice}");
        inventory.text = bag.TotalCount == 0 ? "背包裡還沒有礦材" : rows + $"\n出售總額　${bag.GetTotalValue()}";
        balance.text = $"持有金錢　${manager.Money:N0}";
        int price = manager.NextUpgradeCost;
        equipment.text = price < 0 ? $"裝備 Lv.{manager.EquipmentLevel}\n已達最高等級" :
            $"Lv.{manager.EquipmentLevel} → Lv.{manager.EquipmentLevel + 1}\n升級費用　${price:N0}" +
            (manager.Money < price ? $"\n還差 ${price - manager.Money:N0}" : "");
        sell.interactable = bag.TotalCount > 0;
        upgrade.interactable = price >= 0 && manager.Money >= price;
    }

    public void Sell()
    {
        if (!IsOpen || manager.Inventory.TotalCount == 0) return;
        int count = manager.Inventory.TotalCount;
        receipt.text = $"已出售 {count} 個礦材，收入 ${manager.SellAllOre():N0}";
        Refresh();
        (upgrade.interactable ? upgrade : close).Select();
    }

    public void Upgrade()
    {
        if (!IsOpen || !manager.TryUpgradeEquipment()) return;
        receipt.text = $"裝備已升至 Lv.{manager.EquipmentLevel}";
        Refresh();
        if (!upgrade.interactable) close.Select();
    }

    public void Close()
    {
        if (!IsOpen) return;
        closedFrame = Time.frameCount;
        panel.SetActive(false);
        manager.Resume();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
