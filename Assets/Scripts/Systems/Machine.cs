using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 機台：販賣機（賣礦物）、升級機（花錢升級裝備）、裝備製造機（用礦物合成升級）、還款機（還債）。
/// 在機台物件上加 Collider（勾選 Is Trigger，範圍包住機台前方）再掛上此腳本。
///
/// 測試（鍵盤 / 手把）：走進範圍後按 E 或手把北側按鈕。
/// VR：把手把「按下按鈕」的事件接到 Interact()，或用 XR 的 UnityEvent 呼叫即可。
/// </summary>
[RequireComponent(typeof(Collider))]
public class Machine : MonoBehaviour
{
    public enum MachineType
    {
        SellOre,
        UpgradeEquipment,
        RepayDebt,
        CraftEquipment,
        SealGasSource,
        Teleport
    }

    [Serializable]
    public class OreCost
    {
        public OreData ore;
        public int amount = 1;
    }

    /// <summary>合成配方：從「目標等級 - 1」升到「目標等級」需要的材料。</summary>
    [Serializable]
    public class CraftRecipe
    {
        public int targetLevel = 2;
        public OreCost[] ores;
        [Tooltip("除了礦物之外還要付的錢，0 代表不用")]
        public int money = 0;
    }

    public const string LastMineMarker = "@last";

    [SerializeField] private MachineType type = MachineType.SellOre;
    [Tooltip("還款機專用：每次還多少，0 代表把身上的錢盡量全還")]
    [SerializeField] private int repayAmount = 0;
    [Tooltip("裝備製造機專用：每個等級的合成配方")]
    [SerializeField] private CraftRecipe[] recipes;
    [Tooltip("毒氣閥門專用：要封住的毒氣源頭，留空時使用同一個物件上的 GasSource")]
    [SerializeField] private GasSource gasSource;
    [Tooltip("傳送點專用：要載入的場景名稱（要先加進 Build Settings），例如 Lobby、Level1")]
    [SerializeField] private string targetScene = "";
    [Tooltip("傳送點專用：顯示在提示上的名稱")]
    [SerializeField] private string targetLabel = "";
    [Tooltip("傳送點專用：要先走到第幾關才能使用，1 代表不限制（關卡編號：教學 1、Level1 2、Level2 3、Level3 4）")]
    [SerializeField] private int requiredLevel = 1;
    [SerializeField] private float cooldown = 0.4f;

    internal string Destination => targetScene;
    public bool IsLobbyExit => type == MachineType.Teleport && targetScene == "Lobby";

    private bool playerInside;
    private float nextUseTime;

    /// <summary>玩家目前所在範圍的機台（給 HUD 顯示提示用）。</summary>
    public static Machine Nearby { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Nearby = null;
    }

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    public string Prompt
    {
        get
        {
            GameManager manager = GameManager.Instance;
            switch (type)
            {
                case MachineType.SellOre:
                    return $"按 E（手把 Y）開啟礦材販售（背包總值 ${manager.Inventory.GetTotalValue():N0}）";

                case MachineType.UpgradeEquipment:
                    int cost = manager.NextUpgradeCost;
                    return cost < 0
                        ? "按 E（手把 Y）開啟裝備工坊（裝備已滿級）"
                        : $"按 E（手把 Y）開啟裝備工坊，升級至 Lv.{manager.EquipmentLevel + 1}（${cost:N0}）";

                case MachineType.RepayDebt:
                    return $"按 E（手把 Y）開啟還款機（剩餘欠款 ${manager.Debt:N0}）";

                case MachineType.CraftEquipment:
                    return "按 E（手把 Y）開啟裝備製造機";

                case MachineType.SealGasSource:
                    if (manager.NeedsOxygen)
                        return manager.Stock(Supply.Oxygen) == 0 ? "高壓毒氣！回大廳賣礦機按 Q／RB 買氧氣瓶" :
                            "氧氣瓶　Q／RB 開補給，Enter／A 裝備，左鍵／X 使用";
                    return $"按一下 E 或手把 Y 關閉毒氣閥門 {gasSource?.Number}";

                case MachineType.Teleport:
                    string label = string.IsNullOrEmpty(targetLabel) ? targetScene : targetLabel;
                    if (SceneManager.GetActiveScene().name == "Tutorial" && targetScene == "Lobby" && manager.TotalOreCollected < GameManager.TutorialOreRequired)
                    {
                        return $"先收集礦物再回大廳（{manager.TotalOreCollected}/{GameManager.TutorialOreRequired}）";
                    }
                    if (IsSealedTutorial(manager, ResolveScene(manager)))
                        return label + "（教學礦坑已封閉）";
                    if (manager.TutorialCompleted && ResolveScene(manager) == "Level1" &&
                        manager.Stock(Supply.Scanner) == 0 && manager.ScannerSeconds <= 0)
                        return $"E／Y 進小礦坑　未帶探測器，賣礦機 Q／RB 可買（＄{manager.SupplyPrice(Supply.Scanner):N0}）";
                    if (manager.HasCompletedLevel(3) && ResolveScene(manager) == "Level3" && manager.MissingBottle)
                        return "E／Y 進大礦坑　關閉閥門需氧氣瓶，建議先補給";
                    return manager.HighestLevelReached < requiredLevel
                        ? label + "（尚未解鎖：要先通過第 " + (requiredLevel - 1) + " 關）"
                        : "按 E（手把 Y）傳送到" + label;
            }

            return "";
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!PlayerUtil.IsPlayer(other))
            return;

        playerInside = true;
        Nearby = this;
    }

    // Leaving an overlapping trigger can clear Nearby while still in this station.
    private void OnTriggerStay(Collider other)
    {
        if (Nearby != null || !PlayerUtil.IsPlayer(other)) return;
        playerInside = true;
        Nearby = this;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!PlayerUtil.IsPlayer(other))
            return;

        playerInside = false;
        if (Nearby == this)
            Nearby = null;
    }

    private void OnDisable()
    {
        playerInside = false;
        if (Nearby == this)
            Nearby = null;
    }

    private void Update()
    {
        if (GameHUD.SupplyInput || !playerInside || Nearby != this)
            return;

        bool keyboardPressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        bool gamepadPressed = Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame;
        if (keyboardPressed || gamepadPressed)
            Interact();
    }

    /// <summary>使用機台。VR 的按鈕、UI Button 的 OnClick 都可以直接呼叫這個。</summary>
    public void Interact()
    {
        if (Time.unscaledTime < nextUseTime)
            return;

        GameManager manager = GameManager.Instance;
        if (manager.State != GameState.Playing)
            return;

        nextUseTime = Time.unscaledTime + cooldown;
        switch (type)
        {
            case MachineType.SellOre:
                ShopUI.Instance?.Open(false);
                break;

            case MachineType.UpgradeEquipment:
                ShopUI.Instance?.Open(true);
                break;

            case MachineType.RepayDebt:
                ShopUI.Instance?.OpenTerminal(this);
                break;

            case MachineType.CraftEquipment:
                ShopUI.Instance?.OpenTerminal(this);
                break;

            case MachineType.Teleport:
                Teleport(manager);
                break;

            case MachineType.SealGasSource:
                GasSource target = gasSource != null ? gasSource : GetComponent<GasSource>();
                if (target == null)
                    Debug.LogWarning("Machine（SealGasSource）找不到 GasSource。", this);
                else
                    target.Seal();
                break;
        }
    }

    /// <summary>教學完成後，通往教學場景的傳送會封起來。</summary>
    private static bool IsSealedTutorial(GameManager manager, string scene)
    {
        return manager.TutorialCompleted && scene == "Tutorial";
    }

    private string ResolveScene(GameManager manager)
    {
        return targetScene == LastMineMarker && manager.LastMineScene != null
            ? manager.LastMineScene
            : targetScene;
    }

    private void Teleport(GameManager manager)
    {
        // "@last" = 回到最後待過的礦坑
        string scene = ResolveScene(manager);
        string label = string.IsNullOrEmpty(targetLabel) ? scene : targetLabel;
        if (string.IsNullOrEmpty(scene))
        {
            Debug.LogWarning("Machine（Teleport）還沒指定 Target Scene。", this);
            return;
        }

        if (SceneManager.GetActiveScene().name == "Tutorial" && scene == "Lobby" && manager.TotalOreCollected < GameManager.TutorialOreRequired)
        {
            manager.ShowMessage(
                $"先收集礦物再回大廳（{manager.TotalOreCollected}/{GameManager.TutorialOreRequired}）");
            return;
        }

        if (IsSealedTutorial(manager, scene))
        {
            manager.ShowMessage("教學礦坑已經封閉了，請從上面三個傳送點進入礦坑");
            return;
        }

        if (manager.HighestLevelReached < requiredLevel)
        {
            manager.ShowMessage(label + " 還沒解鎖，要先通過第 " + (requiredLevel - 1) + " 關");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            manager.ShowMessage("找不到場景 " + scene + "（要先加進 Build Settings）");
            return;
        }

        if (scene == "Lobby" && manager.CurrentLevel != null)
            manager.CurrentLevel.DepositDeliveryOre(manager);

        manager.ShowMessage("傳送到" + label);
        SceneManager.LoadScene(scene);
    }

    internal MachineType Kind => type;
    internal int Payment(GameManager manager) => Mathf.Min(manager.Debt,
        repayAmount > 0 ? Mathf.Min(repayAmount, manager.Money) : manager.Money);

    internal CraftRecipe FindRecipe(int targetLevel)
    {
        if (recipes == null)
            return null;

        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i] != null && recipes[i].targetLevel == targetLevel)
                return recipes[i];
        }

        return null;
    }

    /// <summary>列出還缺什麼材料，什麼都不缺就回傳空字串。</summary>
    internal static string DescribeMissing(GameManager manager, CraftRecipe recipe)
    {
        StringBuilder builder = new StringBuilder();
        if (recipe.ores != null)
        {
            for (int i = 0; i < recipe.ores.Length; i++)
            {
                OreCost cost = recipe.ores[i];
                if (cost == null || cost.ore == null || cost.amount <= 0)
                    continue;

                int have = manager.Inventory.Count(cost.ore);
                if (have >= cost.amount)
                    continue;

                if (builder.Length > 0)
                    builder.Append("、");
                builder.Append(cost.ore.DisplayName).Append(" ").Append(have).Append("/").Append(cost.amount);
            }
        }

        if (recipe.money > manager.Money)
        {
            if (builder.Length > 0)
                builder.Append("、");
            builder.Append("金錢 $").Append(manager.Money).Append("/").Append(recipe.money);
        }

        return builder.ToString();
    }

    internal bool TryCraft(GameManager manager)
    {
        if (manager.NextUpgradeCost < 0)
        {
            manager.ShowMessage("裝備已經是最高等級");
            return false;
        }

        int target = manager.EquipmentLevel + 1;
        CraftRecipe recipe = FindRecipe(target);
        if (recipe == null)
        {
            manager.ShowMessage("這個等級沒有合成配方");
            return false;
        }

        // 先確認材料都夠，再一次扣掉，避免扣到一半才發現不夠
        string missing = DescribeMissing(manager, recipe);
        if (missing.Length > 0)
        {
            manager.ShowMessage("材料不足：" + missing);
            return false;
        }

        if (recipe.ores != null)
        {
            for (int i = 0; i < recipe.ores.Length; i++)
            {
                OreCost cost = recipe.ores[i];
                if (cost == null || cost.ore == null || cost.amount <= 0)
                    continue;

                manager.Inventory.TryRemove(cost.ore, cost.amount);
            }
        }

        if (recipe.money > 0)
            manager.TrySpend(recipe.money);

        return manager.GrantEquipmentUpgrade();
    }
}
