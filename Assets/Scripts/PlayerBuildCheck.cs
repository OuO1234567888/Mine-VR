using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Opt-in standalone smoke test. Batch mode isolates saves from the real player.
public sealed class PlayerBuildCheck : MonoBehaviour
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private bool failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Application.isBatchMode ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-mineCheck") < 0) return;
        var runner = new GameObject(nameof(PlayerBuildCheck));
        DontDestroyOnLoad(runner);
        runner.AddComponent<PlayerBuildCheck>();
    }

    private void Awake()
    {
        Application.logMessageReceived += Record;
        Invoke(nameof(Timeout), 90f);
    }

    private void Record(string message, string stack, LogType type)
    {
        if (type is LogType.Error or LogType.Exception or LogType.Assert) failed = true;
    }

    private void Timeout() => Application.Quit(1);

    private IEnumerator Start()
    {
        yield return null;
        if (SceneManager.GetActiveScene().name != "MainMenu")
        {
            Application.Quit(1);
            yield break;
        }
        FindAnyObjectByType<MainMenuUI>().StartGame();
        foreach (string scene in new[] { "Tutorial", "Lobby", "Level1", "Level2", "Level3" })
        {
            if (scene != "Tutorial") yield return SceneManager.LoadSceneAsync(scene);
            while (SceneManager.GetActiveScene().name != scene ||
                   !SceneManager.GetSceneByName("MainMenu").isLoaded) yield return null;
            yield return null;
            var game = GameManager.Instance;
            if (scene == "Lobby")
            {
                game.AddMoney(580);
                ShopUI.Instance.Open(false);
                if (!game.BuySupply(Supply.Oxygen, out _) || !game.BuySupply(Supply.Insurance, out _)) failed = true;
                ShopUI.Instance.Close();
            }
            else
            {
                if (scene == "Level1")
                {
                    if (game.Stock(Supply.Insurance) != 1 || !game.UseSupply(Supply.Oxygen, out _) ||
                        game.OxygenSeconds <= 0 || game.Stock(Supply.Oxygen) != 0) failed = true;
                    Debug.Log("[PlayerCheck] Shop, insurance and oxygen checked");
                }
                if (scene != "Tutorial")
                {
                    var gas = FindAnyObjectByType<GasSystem>();
                    var shader = Resources.Load<Shader>("MineMist");
                    if (!gas || !gas.HasSurface || !shader || !shader.isSupported) failed = true;
                }
                float best = float.PositiveInfinity;
                Vector3 point = default;
                Minable stone = null;
                int layers = 0;
                foreach (var part in FindObjectsByType<Minable>())
                    if (part.ClosestCover(Vector3.zero, null, ref best, ref point, ref layers)) stone = part;
                if (stone == null) failed = true;
                else
                {
                    int before = stone.BuriedCount;
                    for (int layer = 0; layer < layers; layer++)
                        stone.Hit(5, point + layer * Vector3.down, Vector3.up);
                    if (stone.BuriedCount != before - 1 || stone.GetComponent<MeshCollider>().sharedMesh == null)
                        failed = true;
                }
            }
            yield return null;
            Debug.Log("[PlayerCheck] Loaded " + scene);
        }
        Debug.Log(failed ? "[PlayerCheck] FAIL" : "[PlayerCheck] PASS");
        Application.Quit(failed ? 1 : 0);
    }
#endif
}
