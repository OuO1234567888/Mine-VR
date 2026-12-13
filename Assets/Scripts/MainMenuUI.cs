using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private Button startButton;
    [SerializeField] private AudioClip music;
    [SerializeField] private AudioClip focus;
    [SerializeField] private AudioClip confirm;

    private AudioSource audioSource;
    private bool isLoading;

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.clip = music;
        audioSource.loop = true;
        audioSource.volume = 0.45f;
        if (music != null) audioSource.Play();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (startButton != null) startButton.Select();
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
        if (!Application.CanStreamedLevelBeLoaded("MainScene"))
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
            yield return SceneManager.LoadSceneAsync("MainScene");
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
