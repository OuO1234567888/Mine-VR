using System;
using System.Collections.Generic;
using UnityEngine;

public enum GameState
{
    Playing,
    Paused,
    LevelComplete,
    Victory,
    GasKnockout
}

/// <summary>
/// 全遊戲的狀態：金錢、債務、裝備等級、遊戲狀態。切換場景時不會消失。
/// 不需要手動放進場景：第一次有人用到 GameManager.Instance 時會自動建立。
/// 想調整數值（債務、升級價格）的話，可在場景放一個空物件並掛上此腳本。
/// </summary>
public partial class GameManager : MonoBehaviour
{
    private static GameManager instance;
    private static bool quitting;

    private AudioSource feedbackAudio;
    private AudioClip pickupSound;
    private AudioClip tradeSound;
    private AudioClip gasWarningSound;
    private AudioClip completionSound;

    private void PlayFeedback(AudioClip clip)
    {
        if (clip != null)
            feedbackAudio.PlayOneShot(clip);
    }

    public void PlayGasWarning()
    {
        PlayFeedback(gasWarningSound);
    }

    [Header("初始數值")]
    [SerializeField] private int startingDebt = 1_000_000;
    [SerializeField] private int startingMoney = 0;

    [Header("裝備升級")]
    [Tooltip("第 N 個數字 = 從等級 N 升到等級 N+1 的價格。最高等級 = 陣列長度 + 1")]
    [SerializeField] private int[] upgradeCosts = { 15_000, 40_000, 95_000, 170_000 };

    [Header("死亡")]
    [Tooltip("被毒氣毒暈時，是否遺失身上的礦物")]
    [SerializeField] private bool loseOreOnDeath = true;

    public static GameManager Instance
    {
        get
        {
            if (instance == null && !quitting)
            {
                instance = FindFirstObjectByType<GameManager>();
                if (instance == null)
                {
                    GameObject created = new GameObject("GameManager");
                    instance = created.AddComponent<GameManager>();
                }
            }

            return instance;
        }
    }

    public PlayerInventory Inventory { get; private set; }
    public LevelController CurrentLevel { get; private set; }
    public GameState State { get; private set; }

    private readonly HashSet<int> completedLevels = new HashSet<int>();
    private readonly Dictionary<int, int> deliveredOre = new Dictionary<int, int>();
    public bool TutorialMoved { get; private set; }
    public bool TutorialManualOpened { get; private set; }

    public void MarkTutorialManualOpened()
    {
        if (TutorialCompleted || TutorialManualOpened) return;
        TutorialManualOpened = true;
        SaveRun();
    }

    public void MarkTutorialMoved() => TutorialMoved = true;
    public bool HasCompletedLevel(int level) => completedLevels.Contains(level);

    private readonly HashSet<string> sealedValves = new HashSet<string>();
    public bool IsValveSealed(string id) => sealedValves.Contains(id);
    public bool TrySealValve(string id)
    {
        if (State != GameState.Playing || CurrentLevel == null || !CurrentLevel.IsFinalDebtLevel ||
            sealedValves.Contains(id)) return false;
        if (NeedsOxygen)
        {
            ShowMessage(Stock(Supply.Oxygen) == 0 ? "高壓毒氣！回大廳賣礦機按 Q／RB 購買氧氣瓶" :
                "高壓毒氣！Q／RB 選氧氣瓶，Enter／A 裝備，左鍵／X 使用");
            return false;
        }
        sealedValves.Add(id);
        CheckGoals();
        return true;
    }

    private int? finalDebtLevelIndex;
    public const int RequiredValves = 2;
    public int SealedCount => sealedValves.Count;
    public bool FinalGoalMet => finalDebtLevelIndex == 4 && HasCompletedLevel(3) &&
        Debt == 0 && SealedCount >= RequiredValves;
    public string DebtPaidHint => $"已還清，請完成大礦坑閥門任務（{SealedCount}/{RequiredValves}）";
    private int originalDebt;
    private int pendingLevel;
    private int upgradeTarget;
    private int deliveryTarget;

    private (int phase, int value) lastLobbyStep;
    private string cachedLobbyGoal;

    public string LobbyGoal()
    {
        if (!TutorialCompleted && !TutorialManualOpened) return "開啟礦工手冊　F1／手把 LB";
        if (!TutorialCompleted && TotalOreCollected >= TutorialOreRequired && SellCount > 0)
            return "Esc／B 離開商店完成教學";
        (int phase, int value) step = !TutorialCompleted ? (0, Inventory.TotalCount) :
            !HasCompletedLevel(2) ? (LastMineScene == "Level1" ? 2 : 1, EquipmentLevel) :
            !HasCompletedLevel(3) ? (3, DeliveredCount(3)) :
            MissingBottle ? (6, Money >= SupplyPrice(Supply.Oxygen) ? 0 : Inventory.TotalCount > 0 ? -1 : SupplyPrice(Supply.Oxygen) - Money) :
            SealedCount < RequiredValves ? (4, SealedCount) : (5, Debt);
        if (cachedLobbyGoal != null && step == lastLobbyStep) return cachedLobbyGoal;
        lastLobbyStep = step;
        return cachedLobbyGoal = step.phase switch
        {
            0 => step.value > 0 ? "教學最後一步　到賣礦機出售礦物" : "回教學礦坑採礦，再到賣礦機出售",
            1 => "前往小礦坑　目標裝備 Lv.3",
            2 => $"用現金或材料升至 Lv.{upgradeTarget}　目前 Lv.{step.value}",
            3 => $"前往中礦坑　已繳交金礦 {step.value}/{(deliveryTarget > 0 ? deliveryTarget : 5)}",
            6 => step.value == 0 ? "賣礦機 Q／RB 買氧氣瓶" :
                step.value < 0 ? "先賣礦，再買氧氣瓶" : $"回小礦坑採礦　氧氣瓶還差 ${step.value:N0}",
            4 => $"前往大礦坑　已關閉閥門 {step.value}/{RequiredValves}",
            _ => $"閥門任務完成　剩餘債務 ${step.value:N0}"
        };
    }

    public int DeliveredCount(int level)
    {
        return deliveredOre.TryGetValue(level, out int count) ? count : 0;
    }

    public void DepositOre(int level, OreData ore, int required)
    {
        if (ore == null || HasCompletedLevel(level)) return;
        int previous = DeliveredCount(level);
        int deposit = Mathf.Min(required - previous, Inventory.Count(ore));
        if (deposit > 0 && Inventory.TryRemove(ore, deposit))
        {
            deliveredOre[level] = previous + deposit;
            CheckGoals();
            ShowMessage($"已繳交{ore.DisplayName} {previous + deposit}/{required}");
        }
    }

    public int Money { get; private set; }
    public int Debt { get; private set; }
    public int EquipmentLevel { get; private set; }
    public int TotalOreCollected { get; private set; }
    /// <summary>目前玩到的最高關卡編號（教學 1、Level1 2、Level2 3、Level3 4），傳送點用它判斷有沒有解鎖。</summary>
    public int HighestLevelReached { get; private set; }

    /// <summary>最後待過的礦坑場景名稱，大廳的「回到礦坑」傳送點用它決定要回哪裡。</summary>
    public string LastMineScene { get; private set; }
    public int SellCount { get; private set; }

    /// <summary>賣出幾顆礦才算教學的「收集」部分完成。</summary>
    public const int TutorialOreRequired = 3;
    public bool LearningToMine => TrainingMine && TotalOreCollected < TutorialOreRequired;

    /// <summary>收集與販售條件均成立時，通知跨場景的教學結算面板。</summary>
    public int MineNoticePending { get; private set; }

    public void AcknowledgeMineNotice()
    {
        MineNoticePending = 0;
        SaveRun();
    }

    public bool TutorialNoticePending { get; private set; }
    public void AcknowledgeTutorialNotice() => TutorialNoticePending = false;
    public bool TutorialCompleted { get; private set; }

    // 共用同一套倍率，保留各工具在 Inspector 設定的基礎傷害與間隔。
    public static int DamageAt(int level) => level >= 5 ? 3 : level >= 3 ? 2 : 1;
    public static float SpeedAt(int level) => level switch
    {
        >= 5 => 1.6f,
        4 => 1.5f,
        3 => 1.3f,
        2 => 1.2f,
        _ => 1f
    };

    public int MiningDamage => DamageAt(EquipmentLevel);
    public float MiningSpeed => SpeedAt(EquipmentLevel) * (InWorkingMine && RushSeconds > 0 ? 1.5f : 1f);

    public int MaxEquipmentLevel
    {
        get { return upgradeCosts.Length + 1; }
    }

    /// <summary>下一次升級的價格；已達最高等級時回傳 -1。</summary>
    public int NextUpgradeCost
    {
        get
        {
            int index = EquipmentLevel - 1;
            return index >= 0 && index < upgradeCosts.Length ? upgradeCosts[index] : -1;
        }
    }

    public event Action StatsChanged;                 // 金錢、債務、裝備等級改變
    public event Action<GameState> StateChanged;
    public event Action<string> MessageRaised;        // 給 UI 顯示的提示文字
    public event Action PlayerDied;
    public event Action<int> LevelCompleted;          // 參數：關卡編號

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        feedbackAudio = gameObject.AddComponent<AudioSource>();
        feedbackAudio.playOnAwake = false;
        pickupSound = Resources.Load<AudioClip>("OrePickup");
        tradeSound = Resources.Load<AudioClip>("TradeSuccess");
        gasWarningSound = Resources.Load<AudioClip>("GasWarning");
        completionSound = Resources.Load<AudioClip>("LevelClear");

        Inventory = GetComponent<PlayerInventory>();
        if (Inventory == null)
            Inventory = gameObject.AddComponent<PlayerInventory>();

        if (GetComponent<GameHUD>() == null)
            gameObject.AddComponent<GameHUD>();

        ResetRun();
    }

    private void OnApplicationQuit()
    {
        SaveRun();
        quitting = true;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    /// <summary>重新開始整場遊戲（回到主選單重玩時呼叫）。</summary>
    public void ResetRun()
    {
        ResetJournal();
        OreLostOnDeath = 0;
        runActive = false;
        previousJson = null;
        SaveStatus = "";
        recoveredFromBackup = false;
        savedScene = default;
        nextSave = 0f;
        finalDebtLevelIndex = null;
        pendingLevel = upgradeTarget = deliveryTarget = 0;
        sealedValves.Clear();
        completedLevels.Clear();
        deliveredOre.Clear();
        TutorialMoved = false;
        TutorialManualOpened = false;
        CurrentLevel = null;
        Money = startingMoney;
        originalDebt = Debt = startingDebt;
        pendingRestore = null;
        EquipmentLevel = 1;
        TotalOreCollected = 0;
        HighestLevelReached = 1;
        LastMineScene = "Tutorial";
        MineNoticePending = 0;
        TutorialCompleted = false;
        TutorialNoticePending = false;
        SellCount = 0;
        if (Inventory != null)
            Inventory.Clear();

        SetState(GameState.Playing);
        RaiseStatsChanged();
    }

    /// <summary>
    /// 教學關的完成判定放在這裡，不放在教學場景裡：玩家要回大廳賣礦才算完成，
    /// 那時教學場景已經卸載了。完成後解鎖第 1 關，並封閉通往教學關的傳送。
    /// </summary>
    private void Update()
    {
        TickJournal();
        if (!TutorialCompleted && TutorialManualOpened && State == GameState.Playing &&
            TotalOreCollected >= TutorialOreRequired && SellCount >= 1)
        {
            TutorialCompleted = true;
            completedLevels.Add(1);
            if (HighestLevelReached < 2)
                HighestLevelReached = 2;
            TutorialNoticePending = true;
            PlayFeedback(completionSound);
        }

        // 商店關閉後才提示。留在大廳時不能進入會鎖住機台的 LevelComplete 狀態。
        if (pendingLevel == 0 || CurrentLevel != null || State != GameState.Playing)
            return;

        bool upgraded = upgradeTarget > 0 && EquipmentLevel >= upgradeTarget;
        bool delivered = deliveryTarget > 0 && DeliveredCount(pendingLevel) >= deliveryTarget;
        if (!upgraded && !delivered) return;

        int level = pendingLevel;
        pendingLevel = 0;
        CompleteLevel(level);
    }

    // ---------- 關卡 ----------

    public void BeginLevel(LevelController level)
    {
        runActive = true;
        CurrentLevel = level;
        if (level != null && !HasCompletedLevel(level.LevelIndex) &&
            (level.UpgradeTarget > 0 || level.DeliveryTarget > 0))
        {
            pendingLevel = level.LevelIndex;
            upgradeTarget = level.UpgradeTarget;
            deliveryTarget = level.DeliveryTarget;
        }
        if (level != null && level.IsFinalDebtLevel)
            finalDebtLevelIndex = level.LevelIndex;
        if (level != null && level.LevelIndex > HighestLevelReached)
            HighestLevelReached = level.LevelIndex;
        if (level != null && !string.IsNullOrEmpty(level.gameObject.scene.name))
            LastMineScene = level.gameObject.scene.name;
        SetState(GameState.Playing);
    }

    public void CompleteLevel(int levelIndex)
    {
        if (pendingLevel == levelIndex) pendingLevel = 0;
        if (!completedLevels.Add(levelIndex)) return;
        if (levelIndex == 2 || levelIndex == 3)
        {
            HighestLevelReached = Mathf.Max(HighestLevelReached, levelIndex + 1);
            MineNoticePending = levelIndex;
            PlayFeedback(completionSound);
            SaveRun();
        }
        else SetState(GameState.LevelComplete);
        if (LevelCompleted != null)
            LevelCompleted(levelIndex);
    }

    public void Win()
    {
        if (State != GameState.Victory)
            PlayFeedback(completionSound);
        SetState(GameState.Victory);
        CheckGoals(false);
        RecordVictory();
        SaveRun();
    }

    public void Pause()
    {
        if (State != GameState.Playing)
            return;

        Time.timeScale = 0f;
        SetState(GameState.Paused);
    }

    public void Resume()
    {
        if (State != GameState.Paused)
            return;

        Time.timeScale = 1f;
        LastResumeFrame = Time.frameCount;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SetState(GameState.Playing);
    }

    private void SetState(GameState newState)
    {
        if (newState == GameState.GasKnockout || newState == GameState.Victory)
            Time.timeScale = 0f;
        else if (newState != GameState.Paused)
            Time.timeScale = 1f;

        if (State == newState)
            return;

        State = newState;
        if (StateChanged != null)
            StateChanged(newState);
    }

    // ---------- 礦物與金錢 ----------

    public void CollectOre(OreData ore, int amount)
    {
        if (ore == null || amount <= 0)
            return;

        Inventory.Add(ore, amount);
        TotalOreCollected += amount;
        RecordPickup(amount);
        CheckGoals();
        PlayFeedback(pickupSound);
        ShowMessage("+" + amount + " " + ore.DisplayName);
    }

    /// <summary>賣出身上所有礦物，回傳賺到的金額。</summary>
    public int SellAllOre()
    {
        if (Inventory.TotalCount == 0)
        {
            ShowMessage("身上沒有礦物可以賣");
            return 0;
        }

        int earned = Inventory.TakeAll();
        Money = (int)System.Math.Min(int.MaxValue, (long)Money + earned);
        SellCount++;
        journal.revenue = (int)System.Math.Min(int.MaxValue, (long)journal.revenue + earned);
        CheckGoals();
        PlayFeedback(tradeSound);
        ShowMessage("賣出礦物，獲得 $" + earned);
        RaiseStatsChanged();
        return earned;
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0)
            return;

        Money = (int)System.Math.Min(int.MaxValue, (long)Money + amount);
        RaiseStatsChanged();
    }

    public bool TrySpend(int amount)
    {
        if (amount < 0 || Money < amount)
            return false;

        Money -= amount;
        RaiseStatsChanged();
        return true;
    }

    /// <summary>還債。amount 小於等於 0 代表「盡量全還」。</summary>
    public int RepayDebt(int amount)
    {
        if (Debt <= 0)
        {
            ShowMessage(DebtPaidHint);
            return 0;
        }

        int pay = amount > 0 ? amount : Money;
        pay = Mathf.Min(pay, Money, Debt);
        if (pay <= 0)
        {
            ShowMessage("錢不夠，無法還債");
            return 0;
        }

        Money -= pay;
        Debt -= pay;
        RaiseStatsChanged();

        if (FinalGoalMet)
        {
            // The mine controller is unloaded while the player is in the trading lobby.
            if (CurrentLevel != null && CurrentLevel.IsFinalDebtLevel)
                CurrentLevel.ForceComplete();
            else
            {
                CompleteLevel(finalDebtLevelIndex.Value);
                Win();
            }
        }
        else
        {
            PlayFeedback(tradeSound);
            ShowMessage(Debt == 0 ? DebtPaidHint :
                "還款 $" + pay + "，剩餘債務 $" + Debt);
        }
        return pay;
    }

    // ---------- 裝備 ----------

    public bool TryUpgradeEquipment()
    {
        int cost = NextUpgradeCost;
        if (cost < 0)
        {
            ShowMessage("裝備已經是最高等級");
            return false;
        }

        if (!TrySpend(cost))
        {
            ShowMessage("錢不夠，升級需要 $" + cost);
            return false;
        }

        EquipmentLevel++;
        CheckGoals();
        PlayFeedback(tradeSound);
        ShowMessage("裝備升級到 Lv." + EquipmentLevel);
        RaiseStatsChanged();
        return true;
    }

    /// <summary>不扣錢直接升一級（合成機用，材料由呼叫端先扣好）。</summary>
    public bool GrantEquipmentUpgrade()
    {
        if (NextUpgradeCost < 0)
        {
            ShowMessage("裝備已經是最高等級");
            return false;
        }

        EquipmentLevel++;
        CheckGoals();
        PlayFeedback(tradeSound);
        ShowMessage("裝備升級到 Lv." + EquipmentLevel);
        RaiseStatsChanged();
        return true;
    }

    // ---------- 死亡與訊息 ----------

    public int OreLostOnDeath { get; private set; }

    public void RecoverFromGas()
    {
        if (State == GameState.GasKnockout)
            SetState(GameState.Playing);
    }

    public void ReportPlayerDeath()
    {
        if (State != GameState.Playing) return;
        ResolveLoss();
        journal.knockouts++;
        journal.lost += OreLostOnDeath;
        SetState(GameState.GasKnockout);
        ShowMessage($"毒氣中毒，遺失 {OreLostOnDeath} 顆，保險保留 {InsuredLastTime} 顆");

        if (PlayerDied != null)
            PlayerDied();
    }

    public void ShowMessage(string text)
    {
        if (MessageRaised != null)
            MessageRaised(text);
    }

    private void RaiseStatsChanged()
    {
        if (StatsChanged != null)
            StatsChanged();
    }
}
