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
    public static bool IsOpen => Instance != null && (Instance.panel.activeSelf || Instance.browsing);
    [SerializeField] private GameObject panel;
    [SerializeField] private Canvas canvas;
    [SerializeField] private TMP_Text stationTitle;
    [SerializeField] private GameObject salePage, workshopPage;
    [SerializeField] private TMP_Text balance, inventory, equipment, receipt;
    [SerializeField] private TMP_Text dialogue, saleTotal;
    [SerializeField] private Button sell, upgrade, close;
    public static bool ConsumesInput => IsOpen || (Instance != null && Instance.closedFrame == Time.frameCount);
    private int closedFrame = -1;
    private GameManager manager;
    private bool browsing;

    public void ShowSupplies(bool visible)
    {
        browsing = visible;
        panel.SetActive(!visible);
        if (visible) return;
        Refresh();
        SelectStationAction();
    }

    private void SelectStationAction()
    {
        var action = workshopPage.activeSelf ? upgrade : sell;
        (action.interactable ? action : close).Select();
    }

    private void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        var supplies = Instantiate(close, close.transform.parent);
        supplies.name = "補給櫃檯";
        ((RectTransform)supplies.transform).anchoredPosition = new Vector2(-480, -309);
        supplies.onClick = new Button.ButtonClickedEvent();
        supplies.onClick.AddListener(() => GameManager.Instance.GetComponent<GameHUD>().OpenCounter());
        supplies.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        var text = supplies.GetComponentInChildren<TMP_Text>(true);
        text.text = "補給  Q / RB";
        text.fontSize = 26;
        receipt.rectTransform.anchoredPosition = new Vector2(0, -309);
        receipt.rectTransform.sizeDelta = new Vector2(645, 76);
        inventory.enableAutoSizing = true;
        inventory.fontSizeMin = 19;
        inventory.fontSizeMax = 26;
        dialogue.enableAutoSizing = true;
        dialogue.fontSizeMin = 18;
        dialogue.fontSizeMax = 25;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Open(bool workshop)
    {
        manager = GameManager.Instance;
        if (manager.State != GameState.Playing) return;
        manager.Pause();
        Camera view = Camera.main;
        bool stereo = view != null && view.stereoEnabled;
        canvas.renderMode = stereo ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        if (stereo) canvas.worldCamera = view;
        salePage.SetActive(!workshop);
        workshopPage.SetActive(workshop);
        stationTitle.text = workshop ? "裝備工坊" : "礦材販售";
        panel.SetActive(true);
        if (EventSystem.current == null && !panel.GetComponent<EventSystem>())
        {
            panel.AddComponent<EventSystem>();
            panel.AddComponent<InputSystemUIInputModule>();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        receipt.text = workshop ? "" : "出售不包含隨身補給與保單";
        Refresh();
        dialogue.text = workshop ? UpgradeAdvice() :
            manager.Inventory.TotalCount == 0 ? "空背包可賣不了錢。去敲塊礦石，記得把掉下來的礦材帶回來。" :
            $"這袋一共 {manager.Inventory.TotalCount} 個礦材。我出 ${manager.Inventory.GetTotalValue():N0}，你看看合不合意？";
        SelectStationAction();
    }

    private void Update()
    {
        if (!GameHUD.SupplyInput && IsOpen && ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))) Close();
    }

    private string UpgradeAdvice()
    {
        int price = manager.NextUpgradeCost;
        if (price < 0) return "這身裝備已經升到頂了，我這裡沒有更高階的零件啦。";
        if (manager.Money < price)
            return $"還差 ${price - manager.Money:N0}。先到賣礦機賣些礦材，再回來找我。";
        int next = manager.EquipmentLevel + 1;
        return $"升級後每擊 {GameManager.DamageAt(next)} 點，採礦速度 {GameManager.SpeedAt(next):0%}，毒氣累積更慢。";
    }

    private void Refresh()
    {
        var bag = manager.Inventory;
        var rows = new StringBuilder();
        foreach (var item in bag.Items)
            rows.AppendLine($"{item.Key.DisplayName}　×{item.Value}　單價 ${item.Key.SellPrice:N0}　小計 ${(long)item.Value * item.Key.SellPrice:N0}");
        inventory.text = bag.TotalCount == 0 ? "背包裡還沒有礦材" : rows.ToString().TrimEnd();
        saleTotal.text = $"出售總額　${bag.GetTotalValue():N0}";
        balance.text = $"持有金錢　${manager.Money:N0}";
        int price = manager.NextUpgradeCost;
        equipment.text = price < 0 ? $"裝備 Lv.{manager.EquipmentLevel}\n已達最高等級" :
            $"Lv.{manager.EquipmentLevel} → Lv.{manager.EquipmentLevel + 1}\n升級費用　${price:N0}\n" +
            $"每擊傷害　{GameManager.DamageAt(manager.EquipmentLevel)} → {GameManager.DamageAt(manager.EquipmentLevel + 1)}\n" +
            $"採礦速度　{GameManager.SpeedAt(manager.EquipmentLevel):0%} → {GameManager.SpeedAt(manager.EquipmentLevel + 1):0%}" +
            (manager.Money < price ? $"\n還差 ${price - manager.Money:N0}" : "");
        sell.interactable = bag.TotalCount > 0;
        upgrade.interactable = price >= 0 && manager.Money >= price;
    }

    public void Sell()
    {
        if (browsing || !IsOpen || !salePage.activeInHierarchy || manager.Inventory.TotalCount == 0) return;
        int count = manager.Inventory.TotalCount;
        int earned = manager.SellAllOre();
        receipt.text = $"已出售 {count} 個礦材　＋${earned:N0}";
        dialogue.text = $"這批我收下了，${earned:N0} 付給你。下回挖到好礦，再來找我。";
        Refresh();
        SelectStationAction();
    }

    public void Upgrade()
    {
        if (browsing || !IsOpen || !workshopPage.activeInHierarchy || !manager.TryUpgradeEquipment()) return;
        receipt.text = $"裝備已升至 Lv.{manager.EquipmentLevel}";
        dialogue.text = manager.NextUpgradeCost < 0 ? "最後一顆鉚釘也打好了！這是我能做的最高等裝備。" :
            "扣帶收緊、零件也換好了。回礦坑試試，聽到毒氣警報還是要回頭。";
        Refresh();
        if (!upgrade.interactable) close.Select();
    }

    public void Close()
    {
        if (!IsOpen) return;
        browsing = false;
        closedFrame = Time.frameCount;
        panel.SetActive(false);
        manager.Resume();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
