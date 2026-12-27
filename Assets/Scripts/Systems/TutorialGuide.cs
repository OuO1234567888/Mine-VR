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

    // GameplayHUD reads HeldHint in LateUpdate, after movement and the pickaxe cast.
    // Keep the persistent tutorial text safe even when Update runs before the player.
    public static string MiningHint(PlayerController miner)
    {
        var game = GameManager.Instance;
        if (!game.LearningToMine || !game.TutorialManualOpened || !miner.IsAimingAtOre ||
            game.CurrentLevel.Visit?.trainingDrop != null) return null;

        var level = game.CurrentLevel;
        var pos = miner.transform.position;
        if (SampleInReach(level, pos))
        {
            if (!miner.AimsAtScan(level.Visit.exposedSample.transform.position)) return null;
            int progress = miner.AimedPercent;
            if (miner.IsMining) return $"正在挖礦　{progress}%　保持瞄準\n礦石掉落後走近撿取";
            return progress > 0 ? $"已挖掘 {progress}%　按住滑鼠左鍵或手把 X 繼續\n礦石掉落後走近撿取"
                : "已瞄準礦石，按住滑鼠左鍵或手把 X\n礦石掉落後走近撿取";
        }

        if (game.ScannerSeconds <= 0 || !game.GetComponent<GameHUD>().TryScan(level, pos, out var point, out _, out _) ||
            !miner.AimsAtScan(point)) return null;
        if (miner.IsMining) return $"正在敲開岩層　{miner.AimedPercent}%　保持瞄準\n岩層破開後，對準坑底的礦石";
        return miner.AimedPercent > 0 ? $"覆岩已挖掘 {miner.AimedPercent}%　按住滑鼠左鍵或手把 X 繼續\n岩層破開後，對準坑底的礦石"
            : "已瞄準覆岩，按住滑鼠左鍵或手把 X\n岩層破開後，對準坑底的礦石";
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
        {
            var drop = manager.CurrentLevel.Visit.trainingDrop;
            CurrentHint = drop.Blocked ? "岩壁擋住了礦石，往側邊繞到開口\n靠近後就會自動撿取"
                : drop.Pulling ? "礦石吸取中\n確認右上角礦物數量增加再找下一顆"
                : "礦石已掉落，走近台階或坑口\n有高低差也能自動吸取";
        }
        else if (manager.LearningToMine && SampleInReach(manager.CurrentLevel, player.position))
            CurrentHint = "瞄準坑內的彩色礦紋\n若被坑緣擋住，靠近坑口或往側邊移動";
        else if (!manager.TutorialMoved && manager.TotalOreCollected == 0 && manager.ScannerSeconds <= 0)
            CurrentHint = "教學 2/4　用 WASD 或左搖桿走幾步，滑鼠或右搖桿轉向\n按 Q／RB 開補給，選擇探測器";
        else if (manager.TotalOreCollected < GameManager.TutorialOreRequired)
            CurrentHint = manager.ScannerSeconds > 0
                ? $"跟著探測指引走近，將準星移到橘點\n瞄準覆岩後會顯示挖掘按鍵　{manager.TotalOreCollected}/{GameManager.TutorialOreRequired}"
                : manager.TrainingMine && manager.CurrentLevel.TrainingScanExpired
                    ? "探測器已到期，教學可免費再借\nQ／RB 開補給，Enter／A 裝備，左鍵／X 啟用"
                    : "教學 3/4　Q／RB 免費借用探測器\nEnter／A 裝備探測器，左鍵／X 啟用";
        else
            CurrentHint = "教學 4/4　靠近紫色傳送點，按 E／Y 回大廳\n到賣礦機按 E／Y，選「全部出售」";
    }
}
