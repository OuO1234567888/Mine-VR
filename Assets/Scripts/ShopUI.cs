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
    [SerializeField] private GameObject craftPage, paymentPage;
    [SerializeField] private TMP_Text materials, account;
    [SerializeField] private Button craft, repay;
    private Button supplies;
    private Machine terminal;
    public static bool OffersSupplies => IsOpen && Instance.terminal == null;
    public static bool ConsumesInput => IsOpen || (Instance != null && Instance.closedFrame == Time.frameCount);
    private int closedFrame = -1;
    private GameManager manager;
    private bool browsing;

    public void ShowSupplies(bool visible)
    {
        if (!OffersSupplies) return;
        browsing = visible;
        panel.SetActive(!visible);
        if (visible) return;
        if (workshopPage.activeSelf) dialogue.text = UpgradeAdvice();
        Refresh();
        SelectStationAction();
    }

    private void SelectStationAction()
    {
        var action = craftPage.activeSelf ? craft : paymentPage.activeSelf ? repay : workshopPage.activeSelf ? upgrade : sell;
        (action.interactable ? action : close).Select();
    }

    private void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        var sellLabel = sell.GetComponentInChildren<TMP_Text>(true);
        sellLabel.enableAutoSizing = true;
        sellLabel.fontSizeMin = 18;
        sellLabel.fontSizeMax = 28;
        sellLabel.text = "全部出售（手把 A）";
        var exitLabel = close.GetComponentInChildren<TMP_Text>(true);
        exitLabel.enableAutoSizing = true;
        exitLabel.fontSizeMin = 18;
        exitLabel.fontSizeMax = 26;
        exitLabel.text = "離開（Esc / B）";
        supplies = Instantiate(close, close.transform.parent);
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

    public void Open(bool workshop) => OpenStation(workshop, null);

    public void OpenTerminal(Machine machine)
    {
        if (machine != null && (machine.Kind == Machine.MachineType.CraftEquipment ||
            machine.Kind == Machine.MachineType.RepayDebt))
            OpenStation(false, machine);
    }

    private void OpenStation(bool workshop, Machine machine)
    {
        manager = GameManager.Instance;
        if (manager.State != GameState.Playing) return;
        terminal = machine;
        manager.Pause();
        Camera view = Camera.main;
        bool stereo = view != null && view.stereoEnabled;
        canvas.renderMode = stereo ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        if (stereo) canvas.worldCamera = view;
        bool crafting = terminal != null && terminal.Kind == Machine.MachineType.CraftEquipment;
        craftPage.SetActive(crafting);
        paymentPage.SetActive(terminal != null && !crafting);
        supplies.gameObject.SetActive(terminal == null);
        salePage.SetActive(terminal == null && !workshop);
        workshopPage.SetActive(workshop);
        stationTitle.text = crafting ? "裝備製造機" : paymentPage.activeSelf ? "還款機" : workshop ? "裝備工坊" : "礦材販售";
        panel.SetActive(true);
        if (EventSystem.current == null && !panel.GetComponent<EventSystem>())
        {
            panel.AddComponent<EventSystem>();
            panel.AddComponent<InputSystemUIInputModule>();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        receipt.text = workshop || terminal != null ? "" : "出售不包含隨身補給與保單";
        Refresh();
        dialogue.text = crafting ? "先對一下材料。按下確認製造，我才會收料、替你裝上新裝備。" :
            paymentPage.activeSelf ? "確認前先看看會剩多少現金，別把下坑用的補給錢也繳了。" : workshop ? UpgradeAdvice() :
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
        balance.text = $"持有金錢　${manager.Money:N0}";
        if (craftPage.activeSelf)
        {
            var recipe = terminal.FindRecipe(manager.EquipmentLevel + 1);
            craft.interactable = manager.NextUpgradeCost >= 0 && recipe != null &&
                Machine.DescribeMissing(manager, recipe).Length == 0;
            if (manager.NextUpgradeCost < 0) materials.text = "裝備已達最高等級";
            else if (recipe == null) materials.text = "找不到下一級的製造配方";
            else
            {
                var list = new StringBuilder($"裝備 Lv.{manager.EquipmentLevel} → Lv.{recipe.targetLevel}　　持有／需要");
                if (recipe.ores != null)
                    foreach (var cost in recipe.ores)
                        if (cost?.ore != null && cost.amount > 0)
                            list.Append($"\n{cost.ore.DisplayName}　{manager.Inventory.Count(cost.ore)}／{cost.amount}");
                if (recipe.money > 0) list.Append($"\n製造費　${recipe.money:N0}");
                materials.text = list.ToString();
            }
            return;
        }
        if (paymentPage.activeSelf)
        {
            int amount = terminal.Payment(manager);
            repay.interactable = amount > 0;
            int bottlePrice = manager.SupplyPrice(Supply.Oxygen);
            if (manager.HasCompletedLevel(3) && manager.MissingBottle && manager.Money - amount < bottlePrice)
                dialogue.text = $"閥門需要氧氣防護。建議先到賣礦機買氧氣瓶（${bottlePrice:N0}），再還款。";
            account.text = manager.Debt == 0 ? manager.DebtPaidHint :
                $"目前欠款　${manager.Debt:N0}\n本次還款　${amount:N0}\n付款後欠款　${manager.Debt - amount:N0}\n付款後現金　${manager.Money - amount:N0}";
            return;
        }
        var bag = manager.Inventory;
        var rows = new StringBuilder();
        foreach (var item in bag.Items)
            rows.AppendLine($"{item.Key.DisplayName}　×{item.Value}　單價 ${item.Key.SellPrice:N0}　小計 ${(long)item.Value * item.Key.SellPrice:N0}");
        inventory.text = bag.TotalCount == 0 ? "背包裡還沒有礦材" : rows.ToString().TrimEnd();
        saleTotal.text = $"出售總額　${bag.GetTotalValue():N0}";
        int price = manager.NextUpgradeCost;
        equipment.text = price < 0 ? $"裝備 Lv.{manager.EquipmentLevel}\n已達最高等級" :
            $"Lv.{manager.EquipmentLevel} → Lv.{manager.EquipmentLevel + 1}\n升級費用　${price:N0}\n" +
            $"每擊傷害　{GameManager.DamageAt(manager.EquipmentLevel)} → {GameManager.DamageAt(manager.EquipmentLevel + 1)}\n" +
            $"採礦速度　{GameManager.SpeedAt(manager.EquipmentLevel):0%} → {GameManager.SpeedAt(manager.EquipmentLevel + 1):0%}" +
            (manager.Money < price ? $"\n還差 ${price - manager.Money:N0}" : "");
        sell.interactable = bag.TotalCount > 0;
        upgrade.interactable = price >= 0 && manager.Money >= price;
    }

    private void CompleteTrade(string summary)
    {
        // Confirm only the finished trade. Previewing and failed purchases do not write.
        receipt.text = manager.SaveRun() ? summary : summary + "　尚未存檔，請暫停重試";
    }

    public void Sell()
    {
        if (browsing || !IsOpen || !salePage.activeInHierarchy || manager.Inventory.TotalCount == 0) return;
        int count = manager.Inventory.TotalCount;
        int earned = manager.SellAllOre();
        CompleteTrade($"已出售 {count} 個礦材　＋${earned:N0}");
        dialogue.text = $"這批我收下了，${earned:N0} 付給你。下回挖到好礦，再來找我。";
        Refresh();
        SelectStationAction();
    }

    public void Upgrade()
    {
        if (browsing || !IsOpen || !workshopPage.activeInHierarchy || !manager.TryUpgradeEquipment()) return;
        CompleteTrade($"裝備已升至 Lv.{manager.EquipmentLevel}");
        dialogue.text = manager.NextUpgradeCost < 0 ? "最後一顆鉚釘也打好了！這是我能做的最高等裝備。" :
            "扣帶收緊、零件也換好了。回礦坑試試，聽到毒氣警報還是要回頭。";
        Refresh();
        if (!upgrade.interactable) close.Select();
    }

    public void ConfirmCraft()
    {
        if (!craftPage.activeInHierarchy || terminal == null || manager.State != GameState.Paused) return;
        if (terminal.TryCraft(manager))
            CompleteTrade($"製造完成　裝備已升至 Lv.{manager.EquipmentLevel}");
        Refresh();
        SelectStationAction();
    }

    public void ConfirmPayment()
    {
        if (!paymentPage.activeInHierarchy || terminal == null || manager.State != GameState.Paused) return;
        int amount = terminal.Payment(manager);
        if (amount <= 0) return;
        int paid = manager.RepayDebt(amount);
        if (manager.State != GameState.Paused)
        {
            // The victory screen now owns focus and the cursor.
            closedFrame = Time.frameCount;
            panel.SetActive(false);
            return;
        }
        if (paid > 0) CompleteTrade($"還款成功　已償還 ${paid:N0}");
        Refresh();
        SelectStationAction();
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
