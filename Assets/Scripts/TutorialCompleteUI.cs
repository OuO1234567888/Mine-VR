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
        (current.panel.gameObject.activeSelf || current.gameplayHUD.InBlackout || current.closedFrame == Time.frameCount);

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
        bool knockedOut = manager.State == GameState.GasKnockout;
        if (knockedOut && !gameplayHUD.ReadyForDeathPanel) return;
        if (!knockedOut)
        {
            if (manager.State != GameState.Playing || !manager.TutorialNoticePending) return;
            manager.Pause();
        }

        heading.text = knockedOut ? "毒氣中毒" : tutorialHeading;
        summary.text = knockedOut
            ? $"毒氣累積達到 100%，你在礦坑中昏倒了。\n本次遺失礦物 {manager.OreLostOnDeath} 個。重新挑戰會從本關起點出發。"
            : tutorialSummary;
        continueButton.gameObject.SetActive(!knockedOut);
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
        (knockedOut ? retryButton : continueButton).Select();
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
