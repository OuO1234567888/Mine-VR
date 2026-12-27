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

    // Start with X still down after using the scanner. Exercise the live cast and
    // both input bindings against this run's real cover, then the ore beneath it.
    private IEnumerator CheckMiningControls(Gamepad pad, GameHUD hud)
    {
        var player = FindAnyObjectByType<PlayerController>();
        var level = GameManager.Instance.CurrentLevel;
        var labels = FindAnyObjectByType<GameplayHUD>().GetComponentsInChildren<TMPro.TMP_Text>(true);
        bool Shown(string text) => Array.Exists(labels, t => t.isActiveAndEnabled && t.text.Contains(text));
        void Verify(bool ok, string step)
        {
            Debug.Log($"[PlayerCheck] Mining {step}={ok}");
            if (!ok) failed = true;
        }

        if (!hud.TryScan(level, player.transform.position, out var cover, out var layers, out _) || layers != 1)
        {
            Verify(false, "find tutorial cover");
            yield break;
        }
        // Some random deposits are under a low ceiling. RestorePose sends an
        // invalid stand back to spawn, so verify a real standing position first.
        Vector3 feet = default;
        bool StandOver(Vector3 cell)
        {
            feet = cell + .65f * Vector3.up - .2f * Vector3.forward;
            var stand = feet + .1f * Vector3.up;
            player.RestorePose(stand, 0, 85);
            return (player.transform.position - stand).sqrMagnitude < .001f;
        }
        bool positioned = StandOver(cover);
        if (!positioned)
        {
            foreach (var ore in FindObjectsByType<Minable>())
            {
                if (!ore.IsBuried || ore.gameObject.scene != level.gameObject.scene) continue;
                cover = ore.transform.position + Vector3.up;
                positioned = StandOver(cover);
                if (positioned) break;
            }
        }
        // Wait for gravity and the scanner's quarter-second refresh. Check the
        // actual supporting cell instead of relying on a fixed number of frames.
        bool StandingOnTarget()
        {
            var pos = player.transform.position;
            if (!hud.TryScan(level, pos, out var selected, out _, out _) ||
                (cover - selected).sqrMagnitude >= .001f) return false;
            var below = Physics.RaycastAll(pos + Vector3.up * .3f, Vector3.down, .5f);
            return Array.Exists(below, hit => hit.collider.TryGetComponent<Minable>(out var rock) &&
                rock.MatchesScan(hit.point, hit.normal, cover));
        }
        float settleBy = Time.realtimeSinceStartup + 2;
        while (positioned && !StandingOnTarget() && Time.realtimeSinceStartup < settleBy) yield return null;
        yield return null;
        yield return null;
        bool supported = positioned && StandingOnTarget();
        if (!supported) Debug.Log($"[PlayerCheck] Requested cover {cover}, actual feet {player.transform.position}");
        Verify(supported, "standing above scanner-selected cover");
        Verify(player.WaitingForRelease && !player.IsMining && !player.AimsAtScan(cover) &&
            Shown("先放開") && !Shown("按住滑鼠左鍵"), "held scanner button blocked");

        yield return Snapshot("Borrowed");
        InputSystem.QueueStateEvent(pad, new GamepadState());
        // Isolate the distance check from the mine ceiling and other rock faces.
        // A longer ray must hit the probe while the real pickaxe cannot reach it.
        var probe = new GameObject("Mining distance test", typeof(BoxCollider), typeof(Minable));
        probe.transform.position = cover + Vector3.up * 20;
        player.RestorePose(probe.transform.position + Vector3.up * 6 - Vector3.forward * .65f, 0, 85);
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        yield return null;
        var view = Camera.main.transform;
        bool inLine = probe.GetComponent<BoxCollider>().Raycast(new Ray(view.position, view.forward), out var farHit, 10);
        Verify(inLine && !player.InMiningRange(farHit.point) && !player.IsAimingAtOre &&
            !Shown("按住滑鼠左鍵") && Shown("橘點"), "outside reach");
        probe.SetActive(false);
        Destroy(probe);

        // Lay a thin shield on the cover. Keep the player's head clear of the mine ceiling.
        var barrier = new GameObject("Mining occlusion test").AddComponent<BoxCollider>();
        barrier.transform.position = cover + .59f * Vector3.up;
        barrier.size = new Vector3(1, .08f, 1);
        Physics.SyncTransforms();
        player.RestorePose(feet + .1f * Vector3.up, 0, 85);
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
        yield return null;
        yield return null;
        var camera = Camera.main.transform;
        bool obstructed = barrier.Raycast(new Ray(camera.position, camera.forward), out _, 5);
        if (!obstructed || player.IsMining)
            Debug.Log($"[PlayerCheck] Obstruction ray={obstructed} at {camera.position} facing {camera.forward}, barrier={barrier.bounds}, mining={player.IsMining}");
        Verify(obstructed && !player.IsAimingAtOre && !player.IsMining && !Shown("按住滑鼠左鍵"), "blocked by nearer surface");
        barrier.enabled = false;
        Destroy(barrier.gameObject);
        InputSystem.QueueStateEvent(pad, new GamepadState());
        player.RestorePose(feet, 0, 85);
        yield return new WaitForSecondsRealtime(.3f);
        yield return null;
        yield return null;
        Verify(player.AimsAtScan(cover) && !player.AimsAtScan(cover + Vector3.right) &&
            Shown("按住滑鼠左鍵"), "ready on marked cell only");
        yield return Snapshot("MiningReady");

        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
        yield return null;
        Verify(player.IsMining && player.MiningProgress > 0 && player.AimsAtScan(cover), "X damages cover");
        int chipped = player.AimedPercent;
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return null;
        yield return null;
        Verify(chipped > 0 && !player.IsMining && player.AimedPercent == chipped &&
            Shown($"覆岩已挖掘 {chipped}%"), "cover damage on release");
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
        float deadline = Time.realtimeSinceStartup + 4;
        while (level.Visit.exposedSample == null && Time.realtimeSinceStartup < deadline) yield return null;
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return null;
        yield return null;
        var sample = level.Visit.exposedSample;
        Verify(sample != null && !player.AimsAtScan(cover) && player.AimsAtScan(sample.transform.position) &&
            Shown("已瞄準礦石"), "retarget after cover breaks");
        if (sample == null) yield break;
        Verify(player.TryVisibleOreSurface(sample, out var surface) && surface.y > sample.transform.position.y,
            "marker on visible ore face");
        // A visible side has no previous Reveal notification. Direct contact must
        // still select the ore instead of guiding the player back to its cover.
        level.Visit.exposedSample = null;
        yield return null;
        yield return null;
        Verify(level.Visit.exposedSample == sample &&
            hud.TryScan(level, player.transform.position, out var point, out var depth, out _) &&
            depth == 0 && point == sample.transform.position && Shown("已瞄準礦石"),
            "direct ore contact without a reveal notification");
        var mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            var before = sample.MiningProgress;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            deadline = Time.realtimeSinceStartup + 1;
            while (sample.MiningProgress == before && Time.realtimeSinceStartup < deadline) yield return null;
            Verify(player.IsMining && sample.MiningProgress > before, "left mouse damages exposed ore");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            yield return null;
            Verify(Shown($"已挖掘 {Mathf.RoundToInt(sample.MiningProgress * 100)}%"), "actual damage remains visible on release");
            yield return Snapshot("MiningProgress");
        }
        finally { InputSystem.RemoveDevice(mouse); }
    }

    // Save while the real drop is moving up a deep shaft, then reload twice.
    // The platform survives the first scene change and keeps the player at the rim.
    private IEnumerator CheckShaftPickup()
    {
        void Verify(bool ok, string step)
        {
            Debug.Log($"[PlayerCheck] Pickup {step}={ok}");
            if (!ok) failed = true;
        }
        var game = GameManager.Instance;
        var level = game.CurrentLevel;
        var sample = level.Visit.exposedSample;
        if (sample == null) { Verify(false, "exposed ore available"); yield break; }
        var mineral = sample.Mineral;
        var player = FindAnyObjectByType<PlayerController>();
        var feet = player.transform.position + Vector3.up * 30;
        var floor = new GameObject("Pickup rim").AddComponent<BoxCollider>();
        floor.transform.SetParent(transform);
        floor.transform.position = feet - Vector3.up * .5f;
        floor.size = new Vector3(2, 1, 2.4f);
        Physics.SyncTransforms();
        player.RestorePose(feet + Vector3.up * .05f, 0, 75);

        sample.Hit(100, sample.transform.position);
        var drop = level.Visit.trainingDrop;
        if (drop == null) { Verify(false, "real ore drop"); yield break; }
        var start = feet + new Vector3(0, -2.9f, 2);
        drop.transform.position = start;
        var edit = level.Visit.ores.Find(e => e.dropped);
        int count = game.TotalOreCollected;
        int stock = game.Inventory.Count(mineral);
        yield return null;
        Verify(!drop.Pulling && drop.transform.position == start && game.TotalOreCollected == count, "respects spawn delay");
        float by = Time.realtimeSinceStartup + 3;
        while (drop != null && !drop.Pulling && Time.realtimeSinceStartup < by) yield return null;
        if (drop == null || !drop.Pulling) { Verify(false, "shaft attraction"); yield break; }
        var mid = drop.transform.position;
        Verify(mid.y > start.y && Mathf.Abs(mid.z - start.z) < .01f && edit.dropped &&
            edit.position == mid && game.SaveRun(), "lift before crossing rim and save progress");
        if (!game.TryContinue(out var scene) || scene != "Tutorial") { Verify(false, "read pickup save"); yield break; }
        yield return SceneManager.LoadSceneAsync(scene);
        while (!SceneManager.GetSceneByName("MainMenu").isLoaded) yield return null;
        yield return null;
        var loose = FindObjectsByType<OrePickup>();
        Verify(loose.Length == 1 && loose[0].Ore == mineral && (loose[0].transform.position - mid).sqrMagnitude < .001f,
            "one drop at saved position after reload");
        Verify(loose.Length == 1 && game.CurrentLevel.Visit.trainingDrop == loose[0], "tutorial tracks restored drop");
        by = Time.realtimeSinceStartup + 3;
        while (game.TotalOreCollected == count && Time.realtimeSinceStartup < by) yield return null;
        yield return null;
        Verify(game.TotalOreCollected == count + 1 && game.Inventory.Count(mineral) == stock + 1 &&
            !game.CurrentLevel.Visit.ores.Exists(e => e.dropped) && game.CurrentLevel.Visit.trainingDrop == null &&
            Mathf.Abs(PlayerUtil.GetPlayer().position.y - feet.y) < .2f, "collected once without descending");
        FindAnyObjectByType<PlayerController>().ReturnToSpawn();
        Destroy(floor.gameObject);
        if (!game.SaveRun() || !game.TryContinue(out scene) || scene != "Tutorial")
        { Verify(false, "read collected save"); yield break; }
        yield return SceneManager.LoadSceneAsync(scene);
        while (!SceneManager.GetSceneByName("MainMenu").isLoaded) yield return null;
        yield return null;
        Verify(FindObjectsByType<OrePickup>().Length == 0 && game.TotalOreCollected == count + 1 &&
            game.Inventory.Count(mineral) == stock + 1, "no duplicate on second reload");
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
                if (i == 0)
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
                    bool borrowed = game.ScannerSeconds > 0 && TutorialGuide.CurrentHint.Contains("橘點");
                    if (!borrowed) failed = true;
                    Debug.Log($"[PlayerCheck] Tutorial prompts and RB + A + X scanner loan={borrowed}");
                    yield return CheckMiningControls(pad, hud);
                    // The mouse was the last device used. Re-select the gamepad before disconnecting it.
                    Press(GamepadButton.West);
                    yield return null;
                }
                finally { InputSystem.RemoveDevice(pad); }
                if (game.State != GameState.Paused || Time.timeScale != 0) failed = true;
                game.Resume();
                Debug.Log("[PlayerCheck] Checked virtual gamepad manual, save, resume and disconnect");
                yield return CheckShaftPickup();
            }
            if (scene == "Lobby")
            {
                if (game.ScannerSeconds != 0 || game.Stock(Supply.Scanner) != 0) failed = true;
                game.AddMoney(61_000);
                var machines = FindObjectsByType<Machine>();
                foreach (var kind in new[] { Machine.MachineType.CraftEquipment, Machine.MachineType.RepayDebt,
                                             Machine.MachineType.UpgradeEquipment, Machine.MachineType.SellOre })
                {
                    var station = Array.Find(machines, m => m.Kind == kind);
                    if (station == null) { failed = true; continue; }
                    station.Interact();
                    bool shop = kind == Machine.MachineType.UpgradeEquipment || kind == Machine.MachineType.SellOre;
                    if (!ShopUI.IsOpen || ShopUI.OffersSupplies != shop || game.Money != 61_000 ||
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
