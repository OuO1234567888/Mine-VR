using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class TutorialCompleteUI : MonoBehaviour
{
    [SerializeField] private Canvas panel;
    [SerializeField] private Button continueButton;
    [SerializeField] private GameplayHUD gameplayHUD;
    private GameManager manager;
    private static TutorialCompleteUI current;
    private bool changingScene;
    private int closedFrame = -1;
    public static bool ConsumesInput => current != null &&
        (current.panel.gameObject.activeSelf || current.closedFrame == Time.frameCount);

    private void Awake()
    {
        current = this;
        panel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameplayHUD.isActiveAndEnabled || panel.gameObject.activeSelf) return;
        manager = GameManager.Instance;
        if (manager.State != GameState.Playing || !manager.TutorialNoticePending) return;

        manager.Pause();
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
        continueButton.Select();
    }

    public void RetryTutorial()
    {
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
        manager.AcknowledgeTutorialNotice();
        closedFrame = Time.frameCount;
        panel.gameObject.SetActive(false);
        manager.Resume();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
