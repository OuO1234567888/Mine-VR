using UnityEngine;

/// <summary>
/// 第 1 關的教學提示：依序教移動、挖礦、賣礦。每一步完成後自動換下一句，
/// 提示文字由 GameHUD 顯示在畫面下方。
/// 放在第 1 關的任何空物件上，並把 Level 指定為第 1 關的 LevelController
/// （指定後，只有那一關進行中才會顯示提示）。
/// </summary>
public class TutorialGuide : MonoBehaviour
{
    [SerializeField] private LevelController level;
    [Tooltip("走多遠算「學會移動」")]
    [SerializeField] private float moveDistance = 3f;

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

        if (!manager.TutorialMoved && Vector3.Distance(player.position, startPosition) >= moveDistance)
            manager.MarkTutorialMoved();

        if (manager.TutorialCompleted)
            CurrentHint = "";
        else if (!manager.TutorialMoved && manager.TotalOreCollected == 0)
            CurrentHint = "教學 1/3　用左搖桿（WASD）移動，右搖桿（滑鼠）轉視角";
        else if (manager.TotalOreCollected < GameManager.TutorialOreRequired)
            CurrentHint = MineXR.Running
                ? $"教學 2/3　握住側鍵，揮動礦鎬擊中礦石（{manager.TotalOreCollected}/{GameManager.TutorialOreRequired}）"
                : $"教學 2/3　瞄準有礦紋的方塊挖掘，撿起礦物（{manager.TotalOreCollected}/{GameManager.TutorialOreRequired}）";
        else
            CurrentHint = "教學 3/3　從紫色傳送點回交易大廳，在販賣機賣出礦物";
    }
}
