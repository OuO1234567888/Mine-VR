using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    private const string GameplayScene = "MainScene";
    private const string MenuScene = "MainMenu";

    [SerializeField] private GameObject menuPresentation;
    [SerializeField] private GameplayHUD gameplayHUD;
    [SerializeField] private Button startButton;
    [SerializeField] private AudioClip music;
    [SerializeField] private AudioClip focus;
    [SerializeField] private AudioClip confirm;

    private AudioSource audioSource;
    private bool isLoading;

    // A direct gameplay load or a single-scene retry also needs the UI scene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterUIEntry()
    {
        SceneManager.sceneLoaded -= EnsureUIIsLoaded;
        SceneManager.sceneLoaded += EnsureUIIsLoaded;
    }

    private static void EnsureUIIsLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == GameplayScene && !SceneManager.GetSceneByName(MenuScene).IsValid())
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
        Scene game = SceneManager.GetSceneByName(GameplayScene);
        if (game.IsValid() && game.isLoaded)
        {
            if (!isLoading)
                ShowGameplay(game);
            return;
        }
        ShowMenu();
    }

    private void ShowMenu()
    {
        isLoading = false;
        gameplayHUD.gameObject.SetActive(false);
        menuPresentation.SetActive(true);
        if (music != null) audioSource.Play();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (startButton != null) startButton.Select();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == GameplayScene)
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
            if (player != null) break;
        }
        gameplayHUD.BeginSession(player);
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (scene.name == GameplayScene && gameObject.scene.isLoaded)
            ShowMenu();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void Update()
    {
        // Restore navigation if a click outside the buttons cleared selection.
        if (!isLoading && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == null && startButton != null)
            startButton.Select();
    }

    public void PlayFocus()
    {
        if (!isLoading && focus != null) audioSource.PlayOneShot(focus, 0.55f);
    }

    public void StartGame()
    {
        if (isLoading) return;
        if (!Application.CanStreamedLevelBeLoaded(GameplayScene))
        {
            Debug.LogError("MainScene is missing from the active build scene list.", this);
            return;
        }
        StartCoroutine(ConfirmChoice(true));
    }

    public void QuitGame()
    {
        if (!isLoading) StartCoroutine(ConfirmChoice(false));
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
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(GameplayScene, LoadSceneMode.Additive);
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
