using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class TutorialCompleteUI : MonoBehaviour
{
    [SerializeField] private Canvas panel;
    [SerializeField] private Button continueButton;
    [SerializeField] private GameplayHUD gameplayHUD;
    [SerializeField] private TMP_Text heading;
    [SerializeField] private TMP_Text summary;
    [SerializeField] private Button retryButton;
    private int page;
    private TMP_Text pageButton;
    private string continueLabel;
    private string tutorialHeading;
    private string tutorialSummary;
    private GameManager manager;
    private static TutorialCompleteUI current;
    private bool changingScene;
    private int closedFrame = -1;
    public static bool ConsumesInput => current != null &&
        (current.panel.gameObject.activeSelf || current.gameplayHUD.InBlackout || current.closedFrame == Time.frameCount ||
         (current.gameplayHUD.isActiveAndEnabled && current.manager != null && current.manager.State == GameState.Victory));

    private void Awake()
    {
        current = this;
        pageButton = continueButton.GetComponentInChildren<TMP_Text>(true);
        continueLabel = pageButton.text;
        tutorialHeading = heading.text;
        tutorialSummary = summary.text;
        panel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameplayHUD.isActiveAndEnabled || panel.gameObject.activeSelf) return;
        manager = GameManager.Instance;
        bool showContinue = false;
        switch (manager.State)
        {
            case GameState.Victory:
                page = 0;
                ShowResults();
                showContinue = true;
                break;
            case GameState.GasKnockout:
                if (!gameplayHUD.ReadyForDeathPanel) return;
                heading.text = "毒氣中毒";
                summary.text = $"毒氣累積達到 100%，你在礦坑中昏倒了。\n遺失 {manager.OreLostOnDeath} 顆，保險保留 {manager.InsuredLastTime} 顆。重新挑戰會從本關起點出發。";
                break;
            case GameState.Playing:
                if (!manager.TutorialNoticePending && manager.MineNoticePending == 0) return;
                manager.Pause();
                if (manager.TutorialNoticePending)
                {
                    heading.text = tutorialHeading;
                    summary.text = tutorialSummary + "\n教學探測器已歸還。賣礦機或升級機按 Q／RB 購買，進礦坑再按 Q／RB 使用。";
                    pageButton.text = continueLabel;
                }
                else
                {
                    bool smallMine = manager.MineNoticePending == 2;
                    string next = smallMine ? "中礦坑" : "大礦坑";
                    heading.text = smallMine ? "小礦坑通關" : "中礦坑通關";
                    summary.text = smallMine ? $"裝備已升至 Lv.{manager.EquipmentLevel}，中礦坑已解鎖。\n啟用探測器後，稀有模式優先找任務金礦。" :
                        $"累計繳交 {manager.DeliveredCount(3)} 顆金礦，大礦坑已解鎖。\n先到賣礦機按 Q／RB 買氧氣瓶，關第二座閥門前使用。";
                    pageButton.text = manager.CurrentLevel != null ? "前往" + next : "繼續探索";
                }
                showContinue = true;
                break;
            default:
                return;
        }

        retryButton.gameObject.SetActive(manager.State != GameState.Paused || manager.MineNoticePending == 0);
        continueButton.gameObject.SetActive(showContinue);
        Camera view = Camera.main;
        bool stereo = view != null && view.stereoEnabled;
        panel.renderMode = stereo ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        if (stereo) panel.worldCamera = view;
        panel.gameObject.SetActive(true);
        if (EventSystem.current == null && !panel.GetComponent<EventSystem>())
        {
            panel.gameObject.AddComponent<EventSystem>();
            panel.gameObject.AddComponent<InputSystemUIInputModule>();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        (showContinue ? continueButton : retryButton).Select();
    }

    public void RetryTutorial()
    {
        if (changingScene || !panel.gameObject.activeSelf) return;
        if (manager.State == GameState.GasKnockout)
        {
            manager.RecoverFromGas();
            ClosePanel();
            return;
        }

        ChangeScene(true);
    }

    public void ReturnToMenu()
    {
        ChangeScene(false);
    }

    private void ChangeScene(bool replay)
    {
        if (changingScene || !panel.gameObject.activeSelf) return;
        changingScene = MainMenuUI.LeaveTutorialResults(replay);
    }

    private void ShowResults()
    {
        heading.text = page == 0 ? $"通關 {manager.Rank}　{manager.Score} 分　1/3" : page == 1 ? "探險紀錄　2/3" : "本輪成就　3/3";
        summary.enableAutoSizing = true;
        summary.fontSizeMin = 19;
        summary.fontSizeMax = 30;
        summary.text = manager.ResultsPage(page);
        pageButton.text = page == 2 ? "回到總覽" : "下一頁";
    }

    public void ContinueGame()
    {
        if (changingScene || !panel.gameObject.activeSelf) return;
        if (manager.State == GameState.Victory)
        {
            page = (page + 1) % 3;
            ShowResults();
            return;
        }
        if (manager.State != GameState.Paused) return;
        var mine = manager.CurrentLevel;
        int finished = manager.MineNoticePending;
        if (manager.TutorialNoticePending)
        {
            manager.AcknowledgeTutorialNotice();
            finished = 0;
        }
        else manager.AcknowledgeMineNotice();
        manager.Resume();
        ClosePanel();
        if (mine != null && mine.LevelIndex == finished) mine.AdvanceAfterNotice();
    }

    private void ClosePanel()
    {
        closedFrame = Time.frameCount;
        panel.gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
