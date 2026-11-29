using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuUI : MonoBehaviour
{
    private bool isLoading;

    public void StartGame()
    {
        if (isLoading) return;

        isLoading = true;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync("Tutorial");
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}