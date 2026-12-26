using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Opt-in standalone smoke test. Batch mode isolates saves from the real player.
public sealed class PlayerBuildCheck : MonoBehaviour
{
    public static bool IsTest => Application.isBatchMode || Preview;
    private static readonly bool Preview =
        Array.IndexOf(Environment.GetCommandLineArgs(), "-mineShots") >= 0 &&
        Array.IndexOf(Environment.GetCommandLineArgs(), "-mineCheck") >= 0;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private bool failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!IsTest ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-mineCheck") < 0) return;
        Application.runInBackground = true;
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

    private static IEnumerator Snapshot(string name)
    {
        if (!Preview || Application.isBatchMode) yield break;
        // Minimized Windows swap chains can contain black frames. Render the scene
        // and its overlay canvases offscreen for opt-in layout review.
        var camera = Camera.main ?? FindAnyObjectByType<Camera>();
        if (camera == null) yield break;
        var canvases = Array.FindAll(FindObjectsByType<Canvas>(), c =>
            c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay);
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var oldTarget = camera.targetTexture;
        camera.targetTexture = target;
        foreach (var canvas in canvases)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .1f;
        }
        for (int i = 0; i < 8; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        pixels.Apply();
        RenderTexture.active = previous;
        foreach (var canvas in canvases) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        camera.targetTexture = oldTarget;
        RenderTexture.ReleaseTemporary(target);
        string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "Render-" + name + ".png"), pixels.EncodeToPNG());
        Destroy(pixels);
    }

    private IEnumerator CheckValveControls()
    {
        var actor = PlayerUtil.GetPlayer().GetComponent<CharacterController>();
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            for (int i = 0; i < 3; ++i)
            {
                var valve = GasSource.Nearest(actor.transform.position);
                if (valve == null) { failed = true; yield break; }
                if (Preview)
                {
                    var direction = Vector3.ProjectOnPlane(valve.transform.position - actor.transform.position, Vector3.up);
                    actor.GetComponent<PlayerController>().RestorePose(actor.transform.position, Quaternion.LookRotation(direction).eulerAngles.y, 6f);
                    yield return Snapshot("Approach" + valve.Number);
                }
                for (int step = 0; step < 160; ++step)
                {
                    var delta = Vector3.ProjectOnPlane(valve.transform.position - actor.transform.position, Vector3.up);
                    if (delta.magnitude < 1.65f) break;
                    actor.Move(delta.normalized * .15f + Vector3.down * .05f);
                    if (step % 4 == 3) yield return null;
                }
                float deadline = Time.realtimeSinceStartup + 1;
                while (!valve.InReach && Time.realtimeSinceStartup < deadline) yield return null;
                if (!valve.InReach)
                {
                    Debug.Log($"[PlayerCheck] Valve {valve.Number} unreachable at {actor.transform.position}");
                    failed = true;
                    yield break;
                }
                // Wait for a full Update (prompt) and LateUpdate (canvas) after trigger entry.
                yield return null;
                yield return null;
                var hud = FindAnyObjectByType<GameplayHUD>();
                var labels = hud.GetComponentsInChildren<TMPro.TMP_Text>();
                bool prompt = Array.Exists(labels, label => label.text == Machine.Nearby.Prompt);
                bool task = Array.Exists(labels, label => label.text == GameManager.Instance.CurrentLevel.GetObjectiveText());
                Debug.Log($"[PlayerCheck] Valve {valve.Number} HUD prompt={prompt}, task={task}");
                if (!prompt || !task) { failed = true; yield break; }
                if (i == 1)
                {
                    var game = GameManager.Instance;
                    if (!Machine.Nearby.Prompt.Contains("氧氣瓶") || !game.NeedsOxygen) failed = true;
                    yield return Snapshot("Pressure");
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.RightShoulder));
                    yield return null;
                    if (!GameHUD.SuppliesOpen) failed = true;
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                    yield return null;
                    var hand = actor.GetComponentInChildren<HeldItemController>();
                    if (hand == null || hand.CurrentItem != HeldItemController.Item.Oxygen ||
                        game.OxygenSeconds > 0 || game.Stock(Supply.Oxygen) != 1) failed = true;
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return null;
                    if (hand == null || hand.CurrentItem != HeldItemController.Item.Pickaxe) failed = true;
                    if (game.OxygenSeconds <= 0 || game.Stock(Supply.Oxygen) != 0 ||
                        !Machine.Nearby.Prompt.Contains("手把 Y")) failed = true;
                    Debug.Log($"[PlayerCheck] RB + A + X activated valve protection, seconds={game.OxygenSeconds}");
                }
                yield return Snapshot("Valve" + valve.Number);
                bool usePad = i == 1;
                if (usePad) InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                else InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                bool closed = !valve.gameObject.activeSelf && GameManager.Instance.SealedCount == i + 1;
                Debug.Log($"[PlayerCheck] Valve {valve.Number} via {(usePad ? "Y" : "E")} closed={closed}, count={GameManager.Instance.SealedCount}");
                if (!closed) { failed = true; yield break; }
            }
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(pad);
            GameManager.Instance.Resume();
        }
    }

    private IEnumerator Start()
    {
        yield return null;
        if (SceneManager.GetActiveScene().name != "MainMenu")
        {
            Application.Quit(1);
            yield break;
        }
        yield return Snapshot("Menu");
        FindAnyObjectByType<MainMenuUI>().StartGame();
        foreach (string scene in new[] { "Tutorial", "Lobby", "Level1", "Level2", "Level3" })
        {
            if (scene != "Tutorial") yield return SceneManager.LoadSceneAsync(scene);
            while (SceneManager.GetActiveScene().name != scene ||
                   !SceneManager.GetSceneByName("MainMenu").isLoaded) yield return null;
            yield return null;
            var game = GameManager.Instance;
            yield return Snapshot(scene);
            if (scene != "Lobby")
            {
                var player = FindAnyObjectByType<PlayerController>();
                var view = player.GetComponentInChildren<Camera>();
                Physics.SyncTransforms();
                var feet = player.transform.position;
                var below = Physics.RaycastAll(feet + Vector3.up * .3f, Vector3.down, .65f);
                bool grounded = Array.Exists(below, hit => hit.collider.GetComponent<Minable>() != null);
                Debug.Log($"[PlayerCheck] {scene} camera={view.transform.position}, feet={feet}, grounded={grounded}");
                if (!grounded || Camera.main != view) failed = true;
            }
            if (scene == "Tutorial")
            {
                var pad = InputSystem.AddDevice<Gamepad>();
                var hud = game.GetComponent<GameHUD>();
                void Press(GamepadButton key) => InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(key));
                try
                {
                    Press(GamepadButton.LeftShoulder);
                    yield return null;
                    if (game.State != GameState.Paused || hud.ManualPage != 0) failed = true;
                    Press(GamepadButton.DpadRight);
                    yield return null;
                    if (hud.ManualPage != 1) failed = true;
                    Press(GamepadButton.East);
                    yield return null;
                    if (game.State != GameState.Paused || hud.ManualPage >= 0) failed = true;
                    Press(GamepadButton.RightShoulder);
                    yield return null;
                    if (!GameManager.HasSave || !game.SaveStatus.StartsWith("已儲存") || GameHUD.SuppliesOpen) failed = true;
                    Press(GamepadButton.South);
                    yield return null;
                    if (game.State != GameState.Playing) failed = true;
                    if (!game.TutorialManualOpened) failed = true;
                    game.MarkTutorialMoved();
                    yield return null;
                    yield return null;
                    if (!TutorialGuide.CurrentHint.Contains("借用探測器") ||
                        hud.TryScan(game.CurrentLevel, Vector3.zero, out _, out _, out _)) failed = true;
                    yield return Snapshot("Borrow");
                    Press(GamepadButton.RightShoulder);
                    yield return null;
                    if (!GameHUD.SuppliesOpen) failed = true;
                    Press(GamepadButton.South);
                    yield return null;
                    yield return null;
                    var hand = FindAnyObjectByType<HeldItemController>();
                    if (hand == null || hand.CurrentItem != HeldItemController.Item.Scanner ||
                        game.ScannerSeconds > 0 || GameHUD.SuppliesOpen) failed = true;
                    Debug.Log($"[PlayerCheck] Scanner before X: item={hand?.CurrentItem}, cursor={Cursor.lockState}, state={game.State}");
                    Press(GamepadButton.West);
                    yield return null;
                    yield return null;
                    if (hand == null || hand.CurrentItem != HeldItemController.Item.Pickaxe ||
                        FindAnyObjectByType<PlayerController>().IsMining) failed = true;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return null;
                    bool borrowed = game.ScannerSeconds > 0 && TutorialGuide.CurrentHint.Contains("橘點") &&
                        hud.TryScan(game.CurrentLevel, Vector3.zero, out _, out _, out _);
                    if (!borrowed) failed = true;
                    for (int settle = 0; settle < 4; ++settle) yield return null;
                    var labels = FindAnyObjectByType<GameplayHUD>().GetComponentsInChildren<TMPro.TMP_Text>();
                    bool visible = Array.Exists(labels, t => t.text.Contains("按住滑鼠左鍵"));
                    Debug.Log($"[PlayerCheck] Tutorial digging hint visible={visible}");
                    if (!visible) failed = true;
                    Debug.Log($"[PlayerCheck] Tutorial prompts and RB + A + X scanner loan={borrowed}");
                    yield return Snapshot("Borrowed");
                }
                finally { InputSystem.RemoveDevice(pad); }
                if (game.State != GameState.Paused || Time.timeScale != 0) failed = true;
                game.Resume();
                Debug.Log("[PlayerCheck] Checked virtual gamepad manual, save, resume and disconnect");
            }
            if (scene == "Lobby")
            {
                if (game.ScannerSeconds != 0 || game.Stock(Supply.Scanner) != 0) failed = true;
                game.AddMoney(51_000);
                var machines = FindObjectsByType<Machine>();
                foreach (var kind in new[] { Machine.MachineType.CraftEquipment, Machine.MachineType.RepayDebt,
                                             Machine.MachineType.UpgradeEquipment, Machine.MachineType.SellOre })
                {
                    var station = Array.Find(machines, m => m.Kind == kind);
                    if (station == null) { failed = true; continue; }
                    station.Interact();
                    bool shop = kind == Machine.MachineType.UpgradeEquipment || kind == Machine.MachineType.SellOre;
                    if (!ShopUI.IsOpen || ShopUI.OffersSupplies != shop || game.Money != 51_000 ||
                        game.Debt != 1_000_000 || game.EquipmentLevel != 1) failed = true;
                    if (kind == Machine.MachineType.SellOre) break;
                    yield return Snapshot(kind.ToString());
                    ShopUI.Instance.Close();
                }
                Debug.Log("[PlayerCheck] Checked four station previews and supply availability");
                yield return Snapshot("Shop");
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mineShots") >= 0)
                {
                    game.GetComponent<GameHUD>().OpenCounter();
                    yield return Snapshot("Supplies");
                    game.GetComponent<GameHUD>().CloseCounter();
                }
                if (!game.BuySupply(Supply.Oxygen, out _) || !game.BuySupply(Supply.Insurance, out _) ||
                    !game.BuySupply(Supply.Scanner, out _) || game.Money != 0) failed = true;
                ShopUI.Instance.Close();
            }
            else
            {
                if (scene == "Level1")
                {
                    var hud = game.GetComponent<GameHUD>();
                    bool Scan(out string name) => hud.TryScan(game.CurrentLevel, PlayerUtil.GetPlayer().position,
                        out _, out _, out name);
                    if (game.Stock(Supply.Insurance) != 1 || Scan(out _) || !game.UseSupply(Supply.Scanner, out _) ||
                        !Scan(out string rare) || rare != "稀有礦") failed = true;
                    var pad = InputSystem.AddDevice<Gamepad>();
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadRight));
                    yield return null;
                    if (!Scan(out string nearby) || nearby != "礦脈") failed = true;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadRight));
                    yield return null;
                    InputSystem.RemoveDevice(pad);
                    game.Resume();
                    Debug.Log($"[PlayerCheck] Scanner off, rare, nearby via D-pad: {nearby}");
                }
                if (scene == "Level2")
                {
                    if (!game.GetComponent<GameHUD>().TryScan(game.CurrentLevel, PlayerUtil.GetPlayer().position,
                        out _, out _, out var ore) || ore != game.CurrentLevel.ProspectTarget.DisplayName) failed = true;
                    Debug.Log($"[PlayerCheck] Scanner prioritizes delivery ore: {ore}");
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
            if (scene == "Level3")
            {
                if (Preview)
                {
                    game.CurrentLevel.Gas.RestoreSpread(35f);
                    yield return Snapshot("Mist");
                }
                yield return CheckValveControls();
                var chunks = FindObjectsByType<Minable>();
                int Count()
                {
                    int sum = 0;
                    foreach (var piece in chunks) if (piece != null) sum += piece.BuriedCount;
                    return sum;
                }
                int beforeStress = Count();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 100; i++)
                {
                    Vector3 point = default;
                    float best = float.PositiveInfinity;
                    int depth = 0;
                    Minable rock = null;
                    foreach (var chunk in chunks)
                        if (chunk != null && chunk.ClosestCover(Vector3.zero, null, ref best, ref point, ref depth)) rock = chunk;
                    if (rock == null) { failed = true; break; }
                    for (int j = 0; j < depth; j++)
                        rock.Hit(5, point + j * Vector3.down, Vector3.up);
                    if (i % 5 == 0) yield return null;
                }
                watch.Stop();
                int remaining = Count();
                if (beforeStress - remaining != 100 || !game.SaveRun()) failed = true;
                Debug.Log($"[PlayerCheck] Revealed {beforeStress - remaining} deposits in {watch.ElapsedMilliseconds} ms across 20 frames");
                game.ResetRun();
                if (!game.TryContinue(out string saved) || saved != scene) { Application.Quit(1); yield break; }
                yield return SceneManager.LoadSceneAsync(saved);
                while (!SceneManager.GetSceneByName("MainMenu").isLoaded) yield return null;
                yield return null;
                chunks = FindObjectsByType<Minable>();
                if (Count() != remaining || GasSource.ActiveCount != 0 || game.SealedCount != 3) failed = true;
                Debug.Log($"[PlayerCheck] Remaining after reload {Count()}/{remaining}");
                if (Preview)
                {
                    // Rendering fixture only. The editor suite plays through the actual gates.
                    game.Win();
                    yield return null;
                    yield return Snapshot("Results");
                    var results = FindAnyObjectByType<TutorialCompleteUI>();
                    for (int page = 2; page <= 3; page++)
                    {
                        results.ContinueGame();
                        yield return Snapshot("Results" + page);
                    }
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
