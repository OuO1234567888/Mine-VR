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
                heading.text = "礦坑通關";
                string ending = manager.Debt == 0 ? "債務已還清，你自由了！" : "最終關卡已完成！";
                summary.text = $"{ending}\n採集 {manager.TotalOreCollected} 個礦物　販售 {manager.SellCount} 次" +
                    $"\n剩餘金錢 ${manager.Money:N0}　裝備 Lv.{manager.EquipmentLevel}";
                break;
            case GameState.GasKnockout:
                if (!gameplayHUD.ReadyForDeathPanel) return;
                heading.text = "毒氣中毒";
                summary.text = $"毒氣累積達到 100%，你在礦坑中昏倒了。\n本次遺失礦物 {manager.OreLostOnDeath} 個。重新挑戰會從本關起點出發。";
                break;
            case GameState.Playing:
                if (!manager.TutorialNoticePending) return;
                manager.Pause();
                heading.text = tutorialHeading;
                summary.text = tutorialSummary;
                showContinue = true;
                break;
            default:
                return;
        }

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

    public void ContinueGame()
    {
        if (changingScene || !panel.gameObject.activeSelf) return;
        if (manager.State != GameState.Paused) return;
        manager.AcknowledgeTutorialNotice();
        manager.Resume();
        ClosePanel();
    }

    private void ClosePanel()
    {
        closedFrame = Time.frameCount;
        panel.gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
