using UnityEngine;

/// <summary>
/// 第 1 關的教學提示：依序教移動、挖礦、賣礦、升級。每一步完成後自動換下一句，
/// 提示文字由 GameHUD 顯示在畫面下方。
/// 放在第 1 關的任何空物件上，並把 Level 指定為第 1 關的 LevelController
/// （指定後，只有那一關進行中才會顯示提示）。
/// </summary>
public class TutorialGuide : MonoBehaviour
{
    [SerializeField] private LevelController level;
    [Tooltip("走多遠算「學會移動」")]
    [SerializeField] private float moveDistance = 3f;

    private enum Step
    {
        Move,
        Mine,
        Sell,
        Upgrade,
        Done
    }

    private Step step = Step.Move;
    private bool started;
    private Vector3 startPosition;
    private int collectedAtStart;
    private int soldAtStart;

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
            collectedAtStart = manager.TotalOreCollected;
            soldAtStart = manager.SellCount;
        }

        switch (step)
        {
            case Step.Move:
                if (Vector3.Distance(player.position, startPosition) >= moveDistance)
                    step = Step.Mine;
                break;

            case Step.Mine:
                if (manager.TotalOreCollected > collectedAtStart)
                    step = Step.Sell;
                break;

            case Step.Sell:
                if (manager.SellCount > soldAtStart)
                    step = Step.Upgrade;
                break;

            case Step.Upgrade:
                if (manager.EquipmentLevel > 1)
                    step = Step.Done;
                break;
        }

        CurrentHint = GetHint();
    }

    private string GetHint()
    {
        switch (step)
        {
            case Step.Move:
                return "教學 1/4　用左搖桿（WASD）移動，右搖桿（滑鼠）轉視角，A（空白鍵）跳躍";

            case Step.Mine:
                return "教學 2/4　對準石塊按住攻擊鍵（手把 X／滑鼠左鍵）挖礦，再走近撿起掉落的礦物";

            case Step.Sell:
                return "教學 3/4　走到紫色傳送點按 E（手把 Y）回交易大廳，再到販賣機賣出礦物";

            case Step.Upgrade:
                return "教學 4/4　錢夠了就在大廳的升級機升級裝備，裝備越好，毒氣累積越慢";

            default:
                return "教學完成！完成上方目標後，就能前往下一個礦坑";
        }
    }
}
