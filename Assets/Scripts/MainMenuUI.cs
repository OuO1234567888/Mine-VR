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
    private bool isLoading;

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
        gameplayHUD.gameObject.SetActive(false);
        menuPresentation.SetActive(true);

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

        gameSessionStarted = replay;
        GameManager manager = GameManager.Instance;
        manager.Resume();
        manager.ResetRun();
        SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
        return true;
    }

    public void QuitGame()
    {
        if (!isLoading)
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
            yield return SceneManager.LoadSceneAsync(GameplayScene);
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