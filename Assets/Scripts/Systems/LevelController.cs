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

/// <summary>
/// 每個關卡場景放一個。負責判斷過關、切換下一個場景、死亡後的重生。
/// </summary>
public class LevelController : MonoBehaviour
{
    [Header("關卡")]
    [SerializeField] private int levelIndex = 1;
    [SerializeField] private string levelTitle = "教學";
    [SerializeField] private LevelObjectiveType objective = LevelObjectiveType.Tutorial;

    [Header("過關後")]
    [Tooltip("下一個關卡的場景名稱（必須加進 Build Settings）。最後一關請勾選 Is Final Level")]
    [SerializeField] private string nextSceneName = "";
    [SerializeField] private bool isFinalLevel;
    [SerializeField] private float nextSceneDelay = 3f;

    [Header("場景設定")]
    [Tooltip("可以留空，留空時會在玩家開始遊戲的位置重生")]
    [SerializeField] private Transform respawnPoint;
    [Tooltip("這個關卡的毒氣系統，教學關可以留空")]
    [SerializeField] private GasSystem gas;

    [Header("目標：教學（Tutorial）")]
    [SerializeField] private int tutorialOreRequired = 3;

    [Header("目標：裝備升級（UpgradeEquipment）")]
    [SerializeField] private int targetEquipmentLevel = 3;

    [Header("目標：取得礦物（DeliverOre）")]
    [SerializeField] private OreData deliverOre;
    [SerializeField] private int deliverAmount = 5;

    private bool completed;
    private int collectedAtStart;
    private int soldAtStart;
    private Vector3 startPosition;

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

    private void Start()
    {
        GameManager manager = GameManager.Instance;
        manager.BeginLevel(this);
        manager.PlayerDied += OnPlayerDied;

        collectedAtStart = manager.TotalOreCollected;
        soldAtStart = manager.SellCount;

        Transform player = PlayerUtil.GetPlayer();
        startPosition = player != null ? player.position : Vector3.zero;

        if (gas != null)
            gas.ResetGas();

        manager.ShowMessage("第 " + levelIndex + " 關：" + levelTitle);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.PlayerDied -= OnPlayerDied;
    }

    private void Update()
    {
        GameManager manager = GameManager.Instance;
        if (completed || manager.State != GameState.Playing)
            return;

        if (IsObjectiveMet(manager))
            Complete(manager);
    }

    private bool IsObjectiveMet(GameManager manager)
    {
        switch (objective)
        {
            case LevelObjectiveType.Tutorial:
                return manager.TotalOreCollected - collectedAtStart >= tutorialOreRequired &&
                       manager.SellCount - soldAtStart >= 1;

            case LevelObjectiveType.UpgradeEquipment:
                return manager.EquipmentLevel >= targetEquipmentLevel;

            case LevelObjectiveType.DeliverOre:
                // 必須人在安全區、而且身上有足夠的礦物
                return SafeZone.PlayerInside &&
                       deliverOre != null &&
                       manager.Inventory.Count(deliverOre) >= deliverAmount;

            case LevelObjectiveType.PayOffDebt:
                return manager.Debt <= 0;
        }

        return false;
    }

    /// <summary>直接判定過關（測試或劇情事件用）。</summary>
    public void ForceComplete()
    {
        if (!completed)
            Complete(GameManager.Instance);
    }

    private void Complete(GameManager manager)
    {
        completed = true;

        if (objective == LevelObjectiveType.DeliverOre)
            manager.Inventory.TryRemove(deliverOre, deliverAmount);

        manager.CompleteLevel(levelIndex);

        if (isFinalLevel)
        {
            manager.Win();
            manager.ShowMessage("恭喜通關！");
            return;
        }

        manager.ShowMessage("第 " + levelIndex + " 關完成！");
        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogWarning("LevelController：尚未設定 Next Scene Name，過關後不會切換場景。", this);
            return;
        }

        Invoke(nameof(LoadNextScene), nextSceneDelay);
    }

    private void LoadNextScene()
    {
        SceneManager.LoadScene(nextSceneName);
    }

    private void OnPlayerDied()
    {
        Transform player = PlayerUtil.GetPlayer();
        if (player != null)
        {
            Vector3 target = respawnPoint != null ? respawnPoint.position : startPosition;
            PlayerUtil.Teleport(player, target);
        }

        if (gas != null)
            gas.ResetGas();
    }

    /// <summary>給 HUD 顯示的目標文字。</summary>
    public string GetObjectiveText()
    {
        GameManager manager = GameManager.Instance;
        StringBuilder builder = new StringBuilder();

        switch (objective)
        {
            case LevelObjectiveType.Tutorial:
                int collected = Mathf.Min(tutorialOreRequired, manager.TotalOreCollected - collectedAtStart);
                int sold = Mathf.Min(1, manager.SellCount - soldAtStart);
                builder.Append("收集礦物 ").Append(collected).Append("/").Append(tutorialOreRequired);
                builder.Append("　賣出礦物 ").Append(sold).Append("/1");
                break;

            case LevelObjectiveType.UpgradeEquipment:
                builder.Append("裝備升級到 Lv.").Append(targetEquipmentLevel);
                builder.Append("（目前 Lv.").Append(manager.EquipmentLevel).Append("）");
                break;

            case LevelObjectiveType.DeliverOre:
                string oreName = deliverOre != null ? deliverOre.DisplayName : "礦物";
                builder.Append("取得 ").Append(oreName).Append(" ");
                builder.Append(manager.Inventory.Count(deliverOre)).Append("/").Append(deliverAmount);
                builder.Append("，並帶回安全區");
                break;

            case LevelObjectiveType.PayOffDebt:
                builder.Append("清償全部債務（剩餘 $").Append(manager.Debt).Append("）");
                break;
        }

        return builder.ToString();
    }
}
