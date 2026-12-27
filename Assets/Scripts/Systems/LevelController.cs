using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum LevelObjectiveType
{
    Tutorial,          // 第 1 關：收集礦物並賣出一次
    UpgradeEquipment,  // 第 2 關：把裝備升級到指定等級
    DeliverOre,        // 第 3 關：取得指定礦物並帶回安全區
    PayOffDebt         // 第 4 關：清償全部債務
}

public enum LevelTransition
{
    /// <summary>同一個場景內：傳送玩家到下一關的入口，並啟動下一關（目前專案的做法）。</summary>
    TeleportToNext,
    /// <summary>載入另一個場景（需要加進 Build Settings）。</summary>
    LoadScene,
    /// <summary>過關後什麼都不做（測試用）。</summary>
    None
}

/// <summary>
/// 每個關卡放一個。負責判斷過關、切換到下一關、死亡後的重生。
///
/// 目前專案是「一個關卡一個場景」（Tutorial、Level1、Level2、Level3）：
/// 每個場景放一個 LevelController，過關後載入 Next Scene Name 指定的下一個場景。
/// 也支援「單一場景、多個區域」：把多個 LevelController 放在同一場景，Transition 選 TeleportToNext，
/// 只有勾選 Is Start Level 的那一關一開始會啟動，過關後傳送到下一關的 Entry Point 並啟動它。
/// </summary>
public class LevelController : MonoBehaviour
{
    [Header("關卡")]
    [SerializeField] private int levelIndex = 1;
    [SerializeField] private string levelTitle = "教學";
    [SerializeField] private LevelObjectiveType objective = LevelObjectiveType.Tutorial;
    [Tooltip("只有第一關勾選。沒勾的關卡會等上一關過關後才啟動")]
    [SerializeField] private bool isStartLevel = true;
    [Tooltip("這一關開始時顯示的廣播／劇情文字，可以留空")]
    [TextArea(1, 3)]
    [SerializeField] private string openingMessage = "";

    [Header("場景設定")]
    [Tooltip("玩家進入這一關時出現的位置，也是死亡後重生的位置。留空時：第一關用玩家開始遊戲的位置")]
    [SerializeField] private Transform entryPoint;
    [Tooltip("這個關卡的毒氣系統，教學關可以留空")]
    [SerializeField] private GasSystem gas;

    [Header("過關後")]
    [Tooltip("目前專案是一個關卡一個場景，所以預設是 LoadScene；單一場景多區域才用 TeleportToNext")]
    [SerializeField] private LevelTransition transition = LevelTransition.LoadScene;
    [Tooltip("TeleportToNext 用：下一關的 LevelController")]
    [SerializeField] private LevelController nextLevel;
    [Tooltip("過關時要關掉（隱藏）的物件，例如擋住路的牆或柵欄")]
    [SerializeField] private GameObject[] objectsToOpen;
    [Tooltip("LoadScene 用：下一個場景名稱（必須加進 Build Settings）")]
    [SerializeField] private string nextSceneName = "";
    [Tooltip("最後一關請勾選，過關後會進入通關畫面")]
    [SerializeField] private bool isFinalLevel;
    [Tooltip("過關後等幾秒再傳送／換場景")]
    [SerializeField] private float advanceDelay = 3f;

    [Header("目標：教學（Tutorial）")]
    [SerializeField] private int tutorialOreRequired = 3;

    [Header("目標：裝備升級（UpgradeEquipment）")]
    [SerializeField] private int targetEquipmentLevel = 3;

    [Header("目標：取得礦物（DeliverOre）")]
    [SerializeField] private OreData deliverOre;
    [SerializeField] private int deliverAmount = 5;

    private bool active;
    private bool completed;
    private bool subscribed;
    private Vector3 startPosition;

    // 大廳的機台也能完成目標，離開礦坑前只保存關卡數值。
    public int UpgradeTarget => objective == LevelObjectiveType.UpgradeEquipment ? targetEquipmentLevel : 0;
    public int DeliveryTarget => objective == LevelObjectiveType.DeliverOre && deliverOre != null ? deliverAmount : 0;

    public bool IsFinalDebtLevel => isFinalLevel && objective == LevelObjectiveType.PayOffDebt;

    public int LevelIndex
    {
        get { return levelIndex; }
    }

    public string LevelTitle
    {
        get { return levelTitle; }
    }

    public GasSystem Gas
    {
        get { return gas; }
    }

    public bool IsActive
    {
        get { return active; }
    }

    /// <summary>玩家進入這一關的位置。</summary>
    public Vector3 EntryPosition
    {
        get { return entryPoint != null ? entryPoint.position : transform.position; }
    }

    // Borrowed gear stays in this scene and never enters the player's save or inventory.
    private float trainingUntil;
    public bool TrainingScanExpired => trainingUntil > 0 && Time.time >= trainingUntil;
    public float TrainingScanSeconds => Mathf.Max(0, trainingUntil - Time.time);
    internal bool StartTrainingScan()
    {
        if (levelIndex != 1 || TrainingScanSeconds > 0) return false;
        trainingUntil = Time.time + GameManager.ScanDuration;
        return true;
    }

    public OreData ProspectTarget => objective == LevelObjectiveType.DeliverOre &&
        GameManager.Instance.DeliveredCount(levelIndex) + GameManager.Instance.Inventory.Count(deliverOre) < deliverAmount
        ? deliverOre : null;

    public Minable.Visit Visit { get; private set; }

    private void Start()
    {
        Visit = GameManager.Instance.VisitFor(gameObject.scene.name);
        Minable.BuryMinerals(this);
        if (isStartLevel)
        {
            Activate();
            return;
        }

        // 還沒輪到的關卡：先把毒氣關掉，不然玩家還在別的關卡時它就開始累積了
        if (gas != null)
            gas.enabled = false;
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    /// <summary>啟動這一關（上一關過關後由上一關呼叫）。</summary>
    public void Activate()
    {
        if (active)
            return;

        active = true;

        GameManager manager = GameManager.Instance;
        manager.BeginLevel(this);
        completed = manager.HasCompletedLevel(levelIndex);
        if (completed) OpenPassages();

        if (!subscribed)
        {
            manager.PlayerDied += OnPlayerDied;
            subscribed = true;
        }

        Transform player = PlayerUtil.GetPlayer();
        if (entryPoint != null)
            startPosition = entryPoint.position;
        else if (player != null)
            startPosition = player.position;
        else
            startPosition = transform.position;

        if (gas != null)
        {
            gas.enabled = true;
            gas.ResetGas();
        }

        manager.ShowMessage("第 " + levelIndex + " 關：" + levelTitle);
        if (!completed && IsFinalDebtLevel && manager.MissingBottle)
            manager.ShowMessage("關閉閥門需氧氣瓶。可回大廳賣礦機按 Q／RB 購買。");
        else if (!completed && !string.IsNullOrEmpty(openingMessage))
            manager.ShowMessage(openingMessage);
    }

    private void Unsubscribe()
    {
        if (!subscribed)
            return;

        subscribed = false;
        if (GameManager.Instance != null)
            GameManager.Instance.PlayerDied -= OnPlayerDied;
    }

    private void Update()
    {
        if (!active || completed)
            return;

        GameManager manager = GameManager.Instance;
        if (manager.State != GameState.Playing)
            return;

        if (IsObjectiveMet(manager))
            Complete(manager);
    }

    private bool IsObjectiveMet(GameManager manager)
    {
        switch (objective)
        {
            case LevelObjectiveType.Tutorial:
                // 教學的完成判定在 GameManager（玩家要回大廳賣礦才算完成，那時這個場景已經卸載了），
                // 這裡永遠不會自己過關，也不會自動載入下一個場景
                return false;

            case LevelObjectiveType.UpgradeEquipment:
                return manager.EquipmentLevel >= targetEquipmentLevel;

            case LevelObjectiveType.DeliverOre:
                if (SafeZone.PlayerInside)
                    DepositDeliveryOre(manager);
                return deliverOre != null && manager.DeliveredCount(levelIndex) >= deliverAmount;

            case LevelObjectiveType.PayOffDebt:
                return manager.FinalGoalMet;
        }

        return false;
    }

    public void DepositDeliveryOre(GameManager manager)
    {
        if (active && !completed && objective == LevelObjectiveType.DeliverOre)
            manager.DepositOre(levelIndex, deliverOre, deliverAmount);
    }

    /// <summary>直接判定過關（測試或劇情事件用）。</summary>
    public void ForceComplete()
    {
        if (active && !completed)
            Complete(GameManager.Instance);
    }

    private void Complete(GameManager manager)
    {
        completed = true;
        Unsubscribe();

        if (gas != null)
            gas.enabled = false;

        manager.CompleteLevel(levelIndex);

        if (isFinalLevel)
        {
            manager.Win();
            manager.ShowMessage("恭喜通關！");
            return;
        }

        // 牆、柵欄馬上打開，讓玩家看得到「路通了」
        OpenPassages();

        if (manager.MineNoticePending == levelIndex) return;
        switch (transition)
        {
            case LevelTransition.TeleportToNext:
                if (nextLevel == null)
                {
                    Debug.LogWarning("LevelController：Transition 是 TeleportToNext，但還沒指定 Next Level。", this);
                    return;
                }
                manager.ShowMessage("第 " + levelIndex + " 關完成！即將前往下一關");
                Invoke(nameof(GoToNextLevel), advanceDelay);
                break;

            case LevelTransition.LoadScene:
                if (string.IsNullOrEmpty(nextSceneName))
                {
                    Debug.LogWarning("LevelController：Transition 是 LoadScene，但還沒設定 Next Scene Name。", this);
                    return;
                }
                manager.ShowMessage("第 " + levelIndex + " 關完成！");
                Invoke(nameof(LoadNextScene), advanceDelay);
                break;

            default:
                manager.ShowMessage("第 " + levelIndex + " 關完成！");
                break;
        }
    }

    public void AdvanceAfterNotice()
    {
        if (!completed) return;
        if (transition == LevelTransition.LoadScene && !string.IsNullOrEmpty(nextSceneName))
            LoadNextScene();
        else if (transition == LevelTransition.TeleportToNext && nextLevel != null)
            GoToNextLevel();
    }

    private void OpenPassages()
    {
        if (objectsToOpen != null)
        {
            for (int i = 0; i < objectsToOpen.Length; i++)
            {
                if (objectsToOpen[i] != null)
                    objectsToOpen[i].SetActive(false);
            }
        }
    }

    private void GoToNextLevel()
    {
        if (nextLevel == null)
            return;

        Transform player = PlayerUtil.GetPlayer();
        if (player != null)
            PlayerUtil.Teleport(player, nextLevel.EntryPosition);

        // 先傳送再啟動，下一關才能記到正確的起點
        nextLevel.Activate();
    }

    private void LoadNextScene()
    {
        SceneManager.LoadScene(nextSceneName);
    }

    private void OnPlayerDied()
    {
        if (!active)
            return;

        Transform player = PlayerUtil.GetPlayer();
        if (player != null)
            PlayerUtil.Teleport(player, startPosition);

        if (gas != null)
            gas.ResetGas();
    }

    private (bool done, int first, int second) objectiveState;
    private string cachedObjective;

    /// <summary>給 HUD 顯示的目標文字。</summary>
    public string GetObjectiveText()
    {
        GameManager manager = GameManager.Instance;
        if (objective == LevelObjectiveType.Tutorial && !manager.TutorialManualOpened)
            return "開啟礦工手冊　0/1（F1／手把 LB）";
        var progress = objective switch
        {
            LevelObjectiveType.Tutorial => (Mathf.Min(tutorialOreRequired, manager.TotalOreCollected), Mathf.Min(1, manager.SellCount)),
            LevelObjectiveType.UpgradeEquipment => (manager.EquipmentLevel, 0),
            LevelObjectiveType.DeliverOre => (manager.DeliveredCount(levelIndex), manager.Inventory.Count(deliverOre)),
            LevelObjectiveType.PayOffDebt => (manager.Debt, manager.SealedCount),
            _ => (0, 0)
        };
        var state = (manager.HasCompletedLevel(levelIndex), progress.Item1, progress.Item2);
        if (cachedObjective != null && state == objectiveState) return cachedObjective;
        objectiveState = state;
        if (objectiveState.done) return cachedObjective = levelTitle + "（已完成）";
        StringBuilder builder = new StringBuilder();

        switch (objective)
        {
            case LevelObjectiveType.Tutorial:
                int collected = Mathf.Min(tutorialOreRequired, manager.TotalOreCollected);
                int sold = Mathf.Min(1, manager.SellCount);
                builder.Append("收集礦物 ").Append(collected).Append("/").Append(tutorialOreRequired);
                if (collected >= tutorialOreRequired && sold < 1)
                    builder.Append("　回大廳賣礦");
                else
                    builder.Append("　賣出礦物 ").Append(sold).Append("/1");
                break;

            case LevelObjectiveType.UpgradeEquipment:
                builder.Append("裝備升級到 Lv.").Append(targetEquipmentLevel);
                builder.Append("（目前 Lv.").Append(manager.EquipmentLevel).Append("）");
                break;

            case LevelObjectiveType.DeliverOre:
                string oreName = deliverOre != null ? deliverOre.DisplayName : "礦物";
                builder.Append("已繳交 ").Append(oreName).Append(" ");
                builder.Append(manager.DeliveredCount(levelIndex))
                       .Append("/").Append(deliverAmount);
                builder.Append("　攜帶 ").Append(manager.Inventory.Count(deliverOre))
                       .Append("（帶回安全區繳交）");
                break;

            case LevelObjectiveType.PayOffDebt:
                if (manager.SealedCount < GameManager.RequiredValves)
                    builder.Append("關閉毒氣閥門　")
                        .Append(manager.SealedCount).Append("/").Append(GameManager.RequiredValves);
                else
                    builder.Append("回大廳還款 $").Append(manager.Debt.ToString("N0"));
                break;
        }

        return cachedObjective = builder.ToString();
    }
}
