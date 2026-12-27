using UnityEngine;

/// <summary>
/// 第 1 關的教學提示：依序教手冊、移動、挖礦、賣礦。每一步完成後自動換下一句，
/// 提示文字由 GameHUD 顯示在畫面下方。
/// 放在第 1 關的任何空物件上，並把 Level 指定為第 1 關的 LevelController
/// （指定後，只有那一關進行中才會顯示提示）。
/// </summary>
public class TutorialGuide : MonoBehaviour
{
    [SerializeField] private LevelController level;
    [Tooltip("走多遠算「學會移動」")]
    [SerializeField] private float moveDistance = 3f;

    public static bool SampleInReach(LevelController level, Vector3 position)
    {
        var sample = level.Visit?.exposedSample;
        return sample != null && sample.isActiveAndEnabled && (sample.transform.position - position).sqrMagnitude <= 25f;
    }

    private bool started;
    private Vector3 startPosition;

    /// <summary>目前要顯示的提示，沒有教學進行中就是空字串。</summary>
    public static string CurrentHint { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        CurrentHint = "";
    }

    private void OnDisable()
    {
        CurrentHint = "";
    }

    private void Update()
    {
        GameManager manager = GameManager.Instance;
        bool levelRunning = level == null || (manager.CurrentLevel == level && level.IsActive);
        if (!levelRunning || manager.State != GameState.Playing)
        {
            CurrentHint = "";
            return;
        }

        Transform player = PlayerUtil.GetPlayer();
        if (player == null)
            return;

        if (!started)
        {
            started = true;
            startPosition = player.position;
        }

        Vector3 moved = player.position - startPosition;
        moved.y = 0f;
        if (!manager.TutorialMoved && moved.magnitude >= moveDistance)
            manager.MarkTutorialMoved();

        if (manager.TutorialCompleted)
            CurrentHint = "";
        else if (!manager.TutorialManualOpened)
            CurrentHint = "教學 1/4　按 F1 或手把 LB 開啟礦工手冊，查看基本操作";
        else if (manager.LearningToMine && manager.CurrentLevel.Visit?.trainingDrop != null)
            CurrentHint = "礦石已掉落，走近就會自動撿取\n確認右上角礦物數量增加再找下一顆";
        else if (manager.LearningToMine && SampleInReach(manager.CurrentLevel, player.position))
            CurrentHint = "走近坑口，低頭找帶色礦紋\n對準礦紋後按住左鍵或 X，靠近撿取";
        else if (!manager.TutorialMoved && manager.TotalOreCollected == 0 && manager.ScannerSeconds <= 0)
            CurrentHint = "教學 2/4　用 WASD 或左搖桿走幾步，滑鼠或右搖桿轉向\n接著按 Q／RB 開道具清單，Enter／A 裝備探測器，左鍵／X 啟用";
        else if (manager.TotalOreCollected < GameManager.TutorialOreRequired)
            CurrentHint = manager.ScannerSeconds > 0
                ? $"跟著右側指引走近，將準星移到橘點\n按住滑鼠左鍵或手把 X 挖穿岩層　{manager.TotalOreCollected}/{GameManager.TutorialOreRequired}"
                : manager.TrainingMine && manager.CurrentLevel.TrainingScanExpired
                    ? "探測器已到期，教學可免費再借\n按 Q 或 RB 開補給，再按 Enter 或 A"
                    : "教學 3/4　按 Q 或 RB 開補給\n按 Enter 或 A 借用探測器，再按左鍵或 X 啟用";
        else
            CurrentHint = "教學 4/4　靠近紫色傳送點回交易大廳，在販賣機賣出礦物";
    }
}
