using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    private const string MenuScene = "MainMenu";
    private const string GameplayScene = "Tutorial";

    [SerializeField] private GameObject menuPresentation;
    [SerializeField] private GameplayHUD gameplayHUD;
    [SerializeField] private Button startButton;
    [SerializeField] private AudioClip music;
    [SerializeField] private AudioClip focus;
    [SerializeField] private AudioClip confirm;

    private static bool gameSessionStarted;

    private AudioSource audioSource;
    private AudioListener menuAudioListener;
    private bool isLoading;
    private enum MenuPage { Home, Save, Confirm }
    private MenuPage page;
    private string destination = GameplayScene;

    private TMPro.TMP_Text shift;
    private void SetBanner(MenuPage next)
    {
        if (shift == null)
        {
            var strip = new GameObject("班次資訊", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)strip.transform;
            rect.SetParent(startButton.transform.parent, false);
            rect.sizeDelta = new Vector2(730, 70);
            rect.anchoredPosition = new Vector2(0, 92);
            var background = strip.GetComponent<Image>();
            background.color = new Color(.04f, .075f, .09f, .88f);
            background.raycastTarget = false;
            shift = Instantiate(startButton.GetComponentInChildren<TMPro.TMP_Text>(true), rect);
            shift.rectTransform.sizeDelta = new Vector2(-30, 0);
            shift.fontSize = 29;
            shift.enableAutoSizing = true;
            shift.fontSizeMin = 18;
            shift.fontSizeMax = 29;
            shift.color = new Color(1f,.84f,.53f);
            shift.raycastTarget = false;
        }
        string preview = GameManager.SavePreview();
        shift.text = next == MenuPage.Confirm ? "確認後將從教學重新開始，原有進度會被取代" :
            preview.Length > 0 ? preview : GameManager.Instance.Wins > 0 ? GameManager.Instance.BestRun : "第一班　挖掘礦脈・升級裝備・還清債務";
    }

    private void SetPage(MenuPage next)
    {
        page = next;
        SetBanner(next);
        var first = startButton.GetComponentInChildren<TMPro.TMP_Text>(true);
        var second = menuPresentation.transform.Find("QuitButton");
        if (second == null)
        {
            foreach (var button in menuPresentation.GetComponentsInChildren<Button>(true))
                if (button.name == "QuitButton") second = button.transform;
        }
        if (second == null || first == null)
        {
            Debug.LogError("找不到主選單按鈕", this);
            return;
        }
        var other = second.GetComponentInChildren<TMPro.TMP_Text>(true);
        first.text = next == MenuPage.Home ? "開始遊戲" : next == MenuPage.Save ? "繼續遊戲" : "取消";
        other.text = next == MenuPage.Home ? "離開遊戲" : next == MenuPage.Save ? "重新開始" : "確認覆蓋存檔";
        startButton.Select();
        if (keys == null)
        {
            keys = Instantiate(first, startButton.transform.parent);
            keys.name = "選單按鍵";
            var rect = keys.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(720, 52);
            rect.anchoredPosition = new Vector2(0, -285);
            keys.raycastTarget = false;
            keys.fontSize = 26;
            keys.enableAutoSizing = false;
            keys.alignment = TMPro.TextAlignmentOptions.Center;
            keys.text = "上下選擇　Enter／手把 A 確認";
        }
    }
    private TMPro.TMP_Text keys;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        gameSessionStarted = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterUIEntry()
    {
        SceneManager.sceneLoaded -= EnsureUIIsLoaded;
        SceneManager.sceneLoaded += EnsureUIIsLoaded;
    }

    private static void EnsureUIIsLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == MenuScene)
            return;

        Scene menu = SceneManager.GetSceneByName(MenuScene);
        bool menuIsLoaded = menu.IsValid() && menu.isLoaded;

        if (!gameSessionStarted)
        {
            if (!Application.CanStreamedLevelBeLoaded(MenuScene))
            {
                Debug.LogError("MainMenu is missing from the active build scene list.");
                return;
            }

            SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
            return;
        }

        if (!menuIsLoaded)
            SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Additive);
    }

    private void Awake()
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            menuAudioListener = root.GetComponentInChildren<AudioListener>(true);
            if (menuAudioListener != null)
                break;
        }

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.clip = music;
        audioSource.loop = true;
        audioSource.volume = 0.45f;

        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void Start()
    {
        Scene game = FindLoadedGameplayScene();

        if (game.IsValid())
        {
            ShowGameplay(game);
            return;
        }

        ShowMenu();
    }

    private static Scene FindLoadedGameplayScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);

            if (scene.isLoaded && scene.name != MenuScene)
                return scene;
        }

        return default;
    }

    private void ShowMenu()
    {
        isLoading = false;
        if (menuAudioListener != null)
            menuAudioListener.enabled = true;
        gameplayHUD.gameObject.SetActive(false);
        menuPresentation.SetActive(true);
        SetPage(MenuPage.Home);

        if (music != null)
            audioSource.Play();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (startButton != null)
            startButton.Select();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (gameSessionStarted && scene.name != MenuScene)
            ShowGameplay(scene);
    }

    private void ShowGameplay(Scene game)
    {
        isLoading = true;
        if (menuAudioListener != null)
            menuAudioListener.enabled = false;
        menuPresentation.SetActive(false);
        audioSource.Stop();
        SceneManager.SetActiveScene(game);

        PlayerController player = null;

        foreach (GameObject root in game.GetRootGameObjects())
        {
            player = root.GetComponentInChildren<PlayerController>();
            if (player != null)
                break;
        }

        gameplayHUD.BeginSession(player);
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (scene.name == MenuScene || !gameObject.scene.isLoaded)
            return;

        if (!FindLoadedGameplayScene().IsValid())
            ShowMenu();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void Update()
    {
        if (!isLoading && menuPresentation.activeInHierarchy && page != MenuPage.Home &&
            ((UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) ||
             (UnityEngine.InputSystem.Gamepad.current?.buttonEast.wasPressedThisFrame ?? false)))
            SetPage(page == MenuPage.Confirm ? MenuPage.Save : MenuPage.Home);

        if (!isLoading &&
            EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == null &&
            startButton != null)
        {
            startButton.Select();
        }
    }

    public void PlayFocus()
    {
        if (!isLoading && focus != null)
            audioSource.PlayOneShot(focus, 0.55f);
    }

    public void StartGame()
    {
        if (isLoading)
            return;

        if (!Application.CanStreamedLevelBeLoaded(GameplayScene))
        {
            Debug.LogError(
                GameplayScene + " is missing from the active build scene list.",
                this);
            return;
        }

        if (page == MenuPage.Confirm)
        {
            SetPage(MenuPage.Save);
            return;
        }
        if (page == MenuPage.Home && GameManager.HasSave)
        {
            SetPage(MenuPage.Save);
            return;
        }
        if (page == MenuPage.Save && !GameManager.Instance.TryContinue(out destination))
        {
            startButton.GetComponentInChildren<TMPro.TMP_Text>(true).text = "讀檔失敗";
            return;
        }
        StartCoroutine(ConfirmChoice(true));
    }

    internal static bool LeaveTutorialResults(bool replay)
    {
        string destination = replay ? GameplayScene : MenuScene;
        if (!Application.CanStreamedLevelBeLoaded(destination))
        {
            Debug.LogError(destination + " is missing from the active build scene list.");
            return false;
        }

        GameManager manager = GameManager.Instance;
        if (!replay && manager.State != GameState.Victory && !manager.SaveRun()) return false;
        gameSessionStarted = replay;
        manager.Resume();
        manager.ResetRun();
        SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
        return true;
    }

    public void QuitGame()
    {
        if (isLoading) return;
        if (page == MenuPage.Save)
        {
            SetPage(MenuPage.Confirm);
            return;
        }
        if (page == MenuPage.Confirm)
        {
            GameManager.Instance.ResetRun();
            destination = GameplayScene;
            StartCoroutine(ConfirmChoice(true));
            return;
        }
        StartCoroutine(ConfirmChoice(false));
    }

    private IEnumerator ConfirmChoice(bool start)
    {
        isLoading = true;

        if (confirm != null)
        {
            audioSource.PlayOneShot(confirm);
            yield return new WaitForSecondsRealtime(0.18f);
        }

        if (start)
        {
            gameSessionStarted = true;
            Time.timeScale = 1f;
            if (page != MenuPage.Save && OpeningCinematic.ShouldPlay(replay: page == MenuPage.Confirm))
            {
                audioSource.Stop();
                var label = startButton.GetComponentInChildren<TMPro.TMP_Text>(true);
                OpeningCinematic.PlayBeforeLoading(destination, label != null ? label.font : null);
            }
            else
            {
                yield return SceneManager.LoadSceneAsync(destination);
            }
        }
        else
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}