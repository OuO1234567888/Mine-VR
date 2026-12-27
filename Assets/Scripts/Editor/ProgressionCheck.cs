using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Batch-only smoke test. Use the real menu, scene portals and run state.
public static class ProgressionCheck
{
    const string Key = "MineVR.ProgressionCheck";
    static IEnumerator steps;
    static double deadline;
    static int frame;
    static bool errors;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
    }

    [InitializeOnEnterPlayMode]
    static void Begin(EnterPlayModeOptions options)
    {
        if (!SessionState.GetBool(Key, false)) return;
        SessionState.EraseBool(Key);
        deadline = EditorApplication.timeSinceStartup + 190;
        steps = Play();
        Application.logMessageReceived += (_, _, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors = true;
        };
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Waiting in " + SceneManager.GetActiveScene().name);
            if (!EditorApplication.isPlaying || Time.frameCount < frame) return;
            frame = Time.frameCount + 5;
            if (steps.MoveNext()) return;
            Check(!errors, "No Unity runtime errors");
            Debug.Log("[Progression] PASS");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            EditorApplication.update -= Tick;
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("[Progression] Failed: " + message);
        Debug.Log("[Progression] " + message);
    }

    static Machine Portal(string target) =>
        UnityEngine.Object.FindObjectsByType<Machine>()
            .Single(m => new SerializedObject(m).FindProperty("targetScene").stringValue == target);

    static bool Ready(string name) => SceneManager.GetActiveScene().name == name &&
        SceneManager.GetSceneByName("MainMenu").isLoaded;

    // Freeze movement above the random terrain so the temporary test location
    // cannot become the player's safe position for the later rescue checks.
    static IEnumerator CheckLedgePickup(PlayerController player, OrePickup drop)
    {
        var game = GameManager.Instance;
        var start = player.transform.position;
        var feet = start + Vector3.up * 30;
        player.enabled = false;
        PlayerUtil.Teleport(player.transform, feet);
        if (drop.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
        int initial = game.TotalOreCollected;
        var entry = game.CurrentLevel.Visit.ores.Single(edit => edit.dropped);
        var far = feet + new Vector3(0, 1.1f, 3.7f);
        drop.transform.position = far;
        float wait = Time.time + .6f;
        while (Time.time < wait) yield return null;
        Check(drop != null && drop.transform.position == far && !drop.Pulling, "No pull beyond ledge reach");

        var high = feet + new Vector3(0, 5.4f, 2);
        drop.transform.position = high;
        yield return null;
        Check(drop != null && drop.transform.position == high, "No pull from a different floor");
        var flat = feet + new Vector3(0, .1f, 2.9f);
        drop.transform.position = flat;
        yield return null;
        Check(drop != null && drop.transform.position == flat, "Open flat ground retains normal radius");

        var wall = new GameObject("Pickup test wall").AddComponent<BoxCollider>();
        wall.transform.position = feet + new Vector3(0, 1, 1.5f);
        wall.size = new Vector3(4, 6, .5f);
        Physics.SyncTransforms();
        var ledge = feet + new Vector3(0, 1.1f, 2.9f);
        drop.transform.position = ledge;
        yield return null;
        yield return null;
        Check(drop != null && drop.Blocked && drop.transform.position == ledge &&
            TutorialGuide.CurrentHint.Contains("繞到開口"), "Solid wall blocks pickup and gives a detour hint");
        game.Pause();
        drop.transform.position = player.transform.position + Vector3.up;
        yield return null;
        Check(drop != null && game.TotalOreCollected == initial && entry.dropped, "Pause cannot grant a nearby pickup");
        drop.transform.position = ledge;
        wall.transform.position = feet + new Vector3(0, .5f, 1.5f);
        wall.size = new Vector3(4, 1, .5f);
        Physics.SyncTransforms();
        game.Resume();
        float deadline = Time.realtimeSinceStartup + 3;
        while (drop != null && Time.realtimeSinceStartup < deadline) yield return null;
        Check(drop == null && !entry.dropped && game.TotalOreCollected == initial + 1 &&
            Mathf.Abs(player.transform.position.y - feet.y) < .15f, "Collect once across a 2.9 m step without jumping");
        UnityEngine.Object.Destroy(wall.gameObject);
        PlayerUtil.Teleport(player.transform, start);
        player.enabled = true;
        yield return null;
    }

    static void CheckBurial(int count, OreData gold, int goldCount)
    {
        var view = Camera.main;
        Physics.SyncTransforms();
        var feet = UnityEngine.Object.FindAnyObjectByType<PlayerController>().transform.position;
        Check(view.transform.IsChildOf(UnityEngine.Object.FindAnyObjectByType<PlayerController>().transform) &&
              Physics.RaycastAll(feet + Vector3.up * .3f, Vector3.down, .65f)
                  .Any(hit => hit.collider.GetComponent<Minable>() != null),
              SceneManager.GetActiveScene().name + " camera attached and spawn grounded");


        var parts = UnityEngine.Object.FindObjectsByType<Minable>();
        var healthField = typeof(Minable).GetField("voxelHealth",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        int Entries(Minable p) => ((System.Collections.IDictionary)healthField.GetValue(p)).Count;
        Check(parts.Where(p => p.IsVoxelChunk).All(p => Entries(p) == 0),
            "Intact mine needs zero individual health records");
        int hidden = parts.Sum(p => p.BuriedCount);
        // Active physical ore occupies the cavity below its cover, including before a blast.
        Check(hidden == count && parts.Count(p => p.Mineral != null && p.IsBuried) == count,
            $"Covered deposits {hidden}/{count}");
        Check(parts.Count(p => p.Mineral == gold && p.IsBuried) == goldCount, "Hidden gold " + goldCount);
        int index = GameManager.Instance.CurrentLevel.LevelIndex;
        var map = parts.Where(p => p.Mineral != null && p.IsBuried)
            .ToDictionary(p => Vector3Int.FloorToInt(p.transform.localPosition), p => p.Mineral);
        Check(map.Keys.Select(c => (c.x, c.z)).Distinct().Count() == count, "One ore per shaft");
        int adjacent = map.Count(pair => new[] { Vector3Int.forward, Vector3Int.back, Vector3Int.left, Vector3Int.right }
            .Any(dir => Enumerable.Range(-1, 3).Any(y =>
                map.TryGetValue(pair.Key + dir + y * Vector3Int.up, out var ore) && ore == pair.Value)));
        if (index > 1) Check(adjacent >= count * .8f, $"Connected ore {adjacent}/{count}");
        var point = Vector3.zero;
        int layers = 0;
        float best = float.PositiveInfinity;
        Minable chunk = null;
        foreach (var part in parts)
            if (part.ClosestCover(Vector3.zero, gold, ref best, ref point, ref layers)) chunk = part;
        Check(chunk != null && (index == 4 ? layers == 2 : index == 3 || layers == 1), "Gold depth and prospector");
        Check(chunk.MatchesScan(point + .5f * Vector3.up, Vector3.up, point) &&
            !chunk.MatchesScan(point + .5f * Vector3.up, Vector3.up, point + Vector3.right),
            "Aim confirms only the marked cell, not adjacent stone in the same chunk");
        if (layers == 2)
        {
            chunk.Hit(5, point, Vector3.up);
            Check(parts.Sum(p => p.BuriedCount) == count, "First layer does not reveal deep ore");
            best = float.PositiveInfinity;
            var origin = point + Vector3.down;
            Check(GameManager.Instance.CurrentLevel.Visit.Follow(point, gold, out var signal, out var sampleOre) &&
                  signal == origin && sampleOre == gold, "Second cover keeps the current vein signal");
            Check(chunk.ClosestCover(origin, gold, ref best, ref point, ref layers) && layers == 1 && best < .001f,
                "Prospector moves to second layer");
        }
        chunk.Hit(1, point, Vector3.up);
        Check(Entries(chunk) == 1 && chunk.MiningProgress > 0 && chunk.MiningProgress < 1, "Partial damage shows progress");
        chunk.StopMining();
        chunk.Hit(4, point, Vector3.up);
        var revealed = UnityEngine.Object.FindObjectsByType<Minable>().Single(p => p.Mineral == gold && !p.IsBuried);
        Check(Entries(chunk) == 0 && revealed.transform.position.y < point.y && parts.Sum(p => p.BuriedCount) == count - 1,
            "Breaking cover reveals exactly one ore below");

        var filter = chunk.GetComponent<MeshFilter>();
        var collider = chunk.GetComponent<MeshCollider>();
        var mesh = filter.sharedMesh;
        int vertices = mesh.vertexCount;
        // Pick another intact cell from the authored grid in this chunk.
        var cells = new SerializedObject(chunk).FindProperty("voxelPositions");
        for (int i = 0; i < cells.arraySize; i++)
        {
            var local = (Vector3)cells.GetArrayElementAtIndex(i).vector3IntValue + Vector3.one * .5f;
            var target = chunk.transform.TransformPoint(local);
            if ((target - point).sqrMagnitude < 2f) continue;
            // Do not expose a second ore while testing mesh reuse.
            var probe = target;
            float range = .01f;
            int depth = 0;
            if (chunk.ClosestCover(target, null, ref range, ref probe, ref depth)) continue;
            if (chunk.ClosestCover(target + Vector3.up, null, ref range, ref probe, ref depth)) continue;
            if (chunk.ClosestCover(target + 2 * Vector3.up, null, ref range, ref probe, ref depth)) continue;
            chunk.Hit(5, target);
            Check(mesh == filter.sharedMesh && mesh == collider.sharedMesh && mesh.vertexCount < vertices,
                "Second break reuses chunk mesh and updates collider");
            return;
        }
        throw new Exception("No second stone to test");

    }

    static void CheckVeins()
    {
        var grid = new System.Collections.Generic.List<Vector3Int>();
        for (int x = -20; x <= 20; x++)
            for (int z = -5; z <= 5; z++) grid.Add(new Vector3Int(x, 0, z));
        var deep = new System.Collections.Generic.HashSet<Vector3Int>(grid);
        var types = Enumerable.Repeat("gold", 15).Concat(Enumerable.Repeat("coal", 40)).ToArray();
        var previous = Minable.PlanVeins(3, 0, grid, deep, types);
        bool valid = true;
        for (int seed = 1; seed <= 64; seed++)
        {
            var plan = Minable.PlanVeins(3, seed, grid, deep, types);
            valid &= !plan.SequenceEqual(previous) && plan.SequenceEqual(Minable.PlanVeins(3, seed, grid, deep, types)) &&
                plan.Take(5).All(c => c.y == 0) && plan.Skip(5).Take(10).All(c => c.y == -1) &&
                plan.Skip(15).All(c => c.y == 0) && plan.Select(c => (c.x,c.z)).Distinct().Count() == types.Length;
            previous = plan;
        }
        Check(valid, "64 seeds: stable replay, varied veins, five shallow gold, ten deep gold");
        deep.Clear();
        Check(Minable.PlanVeins(4, 1, grid, deep, types).All(c => c.y == 0), "Thin floor falls back to one cover");
        Check(JsonUtility.FromJson<Minable.Visit>(@"{""seed"":42}").layout == 0, "Batch 9 saves retain legacy shuffle");
    }

    static IEnumerator WalkToValve(GasSource valve)
    {
        var actor = PlayerUtil.GetPlayer().GetComponent<CharacterController>();
        var target = valve.transform.position;
        Physics.SyncTransforms();
        var floor = Physics.RaycastAll(target + Vector3.up * .25f, Vector3.down, .5f)
            .Any(hit => hit.collider.GetComponent<Minable>() != null && Mathf.Abs(hit.point.y - target.y) < .1f);
        Check(floor && valve.GetComponentInChildren<ValveWheel>() != null,
            "Valve " + valve.Number + " handwheel is above the playable floor");
        for (int i = 0; i < 150; i++)
        {
            var offset = Vector3.ProjectOnPlane(target - actor.transform.position, Vector3.up);
            if (offset.magnitude < 1.65f) break;
            actor.Move(offset.normalized * .15f + Vector3.down * .06f);
            if (i % 6 == 5) yield return null;
        }
        float timeout = Time.time + .45f;
        while (!valve.InReach && Time.time < timeout) yield return null;
        Debug.Log($"[Valve] {valve.name} at {target} player={actor.transform.position} nearby={Machine.Nearby}");
        Check(valve.InReach && Machine.Nearby.Prompt.Contains("手把 Y") &&
            GasSource.Nearest(actor.transform.position) == valve, "Walk to valve " + valve.Number + " and see interaction keys");
        Machine.Nearby.Interact();
        Check(!valve.gameObject.activeSelf, "Close valve " + valve.Number + " through the nearby machine");
    }

    static IEnumerator Play()
    {
        while (!Ready("MainMenu")) yield return null;
        UnityEngine.Object.FindAnyObjectByType<MainMenuUI>().StartGame();
        while (!Ready("Tutorial")) yield return null;
        var game = GameManager.Instance;
        var gold = AssetDatabase.LoadAssetAtPath<OreData>("Assets/DataAsset/gold.asset");
        if (Environment.GetCommandLineArgs().Contains("-earnedOnly"))
        {
            var earned = EarnVictory(game, gold);
            while (earned.MoveNext()) yield return null;
            yield break;
        }
        Check(game.Debt == 1_000_000 && game.NextUpgradeCost == 15_000 && gold.SellPrice == 10_000, "Economy defaults");
        // Keep tutorial terrain intact until after testing the portal and scanner.
        Check(Portal("Lobby").Prompt.Contains("先收集"), "Tutorial collection gate retained");
        CheckVeins();
        var display = UnityEngine.Object.FindAnyObjectByType<GameplayHUD>();
        void RefreshCounters()
        {
            display.SetObjective(game.CurrentLevel.GetObjectiveText());
            display.SetMoney(1234);
            display.SetOreCount(25);
            display.SetPoisonNormalized(.15f);
        }
        RefreshCounters();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) RefreshCounters();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Check(bytes == 0, $"1000 unchanged HUD counter and objective updates allocated {bytes} bytes");
        display.SetMoney(game.Money);
        display.SetOreCount(game.Inventory.TotalCount);
        display.SetPoisonNormalized(0f);
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        PlaySettings.Apply(-10, 10, 290, false);
        Check(PlaySettings.Volume == 0 && PlaySettings.Mouse == 25 && PlaySettings.Stick == 250 &&
              !PlaySettings.Guide && AudioListener.volume == 0f, "Settings bounds and mute");
        PlaySettings.Defaults();
        Check(PlaySettings.Volume == 100 && PlaySettings.Mouse == 100 && PlaySettings.Stick == 100 &&
              PlaySettings.Guide && AudioListener.volume == 1f, "Settings defaults");
        Check(PlayerController.RepeatedJump(Vector3.right, 2f) &&
            !PlayerController.RepeatedJump(Vector3.right * 3, 2f) &&
            !PlayerController.RepeatedJump(Vector3.up, 2f) &&
            !PlayerController.RepeatedJump(Vector3.zero, 7f), "Rescue hint only for near-stationary repeated jumps");
        Check(GameHUD.Bearing(0) == "正前方" && GameHUD.Bearing(179) == "正後方" &&
              GameHUD.Bearing(90).StartsWith("右") && GameHUD.Bearing(-90).StartsWith("左"), "Exit directions");
        var sample = new GameObject("Mining progress check", typeof(BoxCollider), typeof(Minable));
        var block = sample.GetComponent<Minable>();
        block.Hit(2, Vector3.zero);
        Check(Mathf.Approximately(block.MiningProgress, .4f), "Mining progress after hit");
        Check(block.MatchesScan(Vector3.zero, Vector3.up, sample.transform.position), "Live ore accepts the reticle");
        block.enabled = false;
        Check(!block.MatchesScan(Vector3.zero, Vector3.up, sample.transform.position), "Disabled ore has no dig prompt");
        block.enabled = true;
        block.Hit(3, Vector3.zero);
        Check(!block.MatchesScan(Vector3.zero, Vector3.up, sample.transform.position), "Broken ore rejects the reticle before deferred destruction");
        var hud = game.GetComponent<GameHUD>();
        bool Scan(out string label) => hud.TryScan(game.CurrentLevel, PlayerUtil.GetPlayer().position, out _, out _, out label);
        Check(!Scan(out _), "No built-in ore markers in tutorial");
        Check(GameHUD.BehindTutorialBanner(80, 16f / 9) && !GameHUD.BehindTutorialBanner(220, 16f / 9) &&
            GameHUD.BehindTutorialBanner(140, 4f / 3), "Tutorial banner has clearance for wide and standard screens");
        Check(GameHUD.ScanEdge(new Vector3(.5f,.5f,1),0) == null &&
              GameHUD.ScanEdge(new Vector3(.5f,-.1f,1),0) == "往下瞄" &&
              GameHUD.ScanEdge(new Vector3(1.1f,.5f,1),0) == "往右瞄" &&
              GameHUD.ScanEdge(new Vector3(.9f,.5f,-1),-170) == "往左轉身", "Scanner edge cues distinguish visible, low, right and behind");
        // Send synthetic keys to the Play Mode buffer. Without a focused
        // Game view the Editor consumes queued keyboard events on its own.
        var keyboard = InputSystem.AddDevice<Keyboard>();
        bool pressH = true, pressQ = false;
        void ApplyKeyboard()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            var state = pressQ ? new KeyboardState(UnityEngine.InputSystem.Key.Q) : pressH ? new KeyboardState(UnityEngine.InputSystem.Key.H) : new KeyboardState();
            InputState.Change(keyboard, state);
            keyboard.MakeCurrent();
        }
        InputSystem.onAfterUpdate += ApplyKeyboard;
        try
        {
            yield return null;
            Check(hud.ShowingGoals, "Keyboard opens achievements");
            pressH = false;
            yield return null;
            pressQ = true;
            yield return null;
            Check(GameHUD.SuppliesOpen && !hud.ShowingGoals, "Q opens supplies without overlapping goals");
            pressQ = false;
            yield return null;
            pressQ = true;
            yield return null;
            Check(!GameHUD.SuppliesOpen, "Q closes supplies");
            pressQ = false;
            yield return null;
        }
        finally
        {
            InputSystem.onAfterUpdate -= ApplyKeyboard;
            InputSystem.RemoveDevice(keyboard);
        }
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            void Press(GamepadButton key) => InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(key));
            Check(!game.TutorialManualOpened && game.CurrentLevel.GetObjectiveText().Contains("礦工手冊"), "First tutorial objective is the manual");
            Press(GamepadButton.LeftShoulder);
            yield return null;
            float manualStart = game.ActiveSeconds;
            Check(game.TutorialManualOpened && hud.ManualPage == 0 && game.State == GameState.Paused, "LB pauses for the field manual");
            Press(GamepadButton.DpadLeft);
            yield return null;
            Check(hud.ManualPage == 3, "Previous chapter wraps to the final page");
            Press(GamepadButton.South);
            yield return null;
            Check(hud.ManualPage == 0 && game.ActiveSeconds == manualStart, "A turns page without resuming time");
            Press(GamepadButton.East);
            yield return null;
            Check(hud.ManualPage == -1 && game.State == GameState.Paused && Ready("Tutorial"), "B returns to pause, not main menu");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            Press(GamepadButton.East);
            yield return null;
            Check(game.State == GameState.Playing && Ready("Tutorial"), "Second B resumes tutorial without leaving to title");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadUp));
            yield return null;
            Check(hud.ShowingGoals, "Gamepad toggles achievements");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Start));
            yield return null;
            Check(game.State == GameState.Paused, "Gamepad pauses");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.RightShoulder));
            yield return null;
            Check(game.State == GameState.Paused && game.SaveStatus.StartsWith("已儲存") && GameManager.HasSave &&
                !GameHUD.SuppliesOpen, "Paused RB saves without opening supplies");
            Check(GameManager.SavePreview().Contains("教學採礦 0/3"), "Save preview shows tutorial progress after reading manual");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadLeft));
            yield return null;
            Check(PlaySettings.Volume == 95, "Gamepad opens settings and adjusts volume");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadUp));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadLeft));
            yield return null;
            Check(!PlaySettings.Vibration && PlaySettings.Volume == 95, "Gamepad disables vibration independently");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return null;
            Check(game.State == GameState.Paused && Ready("Tutorial"), "Settings returns to pause");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            yield return null;
            Check(game.State == GameState.Playing, "Gamepad resumes");
            InputSystem.RemoveDevice(pad);
            yield return null;
            Check(game.State == GameState.Paused && Time.timeScale == 0, "Active gamepad removal pauses play");
            game.Resume();
        }
        finally
        {
            if (pad.added) InputSystem.RemoveDevice(pad);
            PlaySettings.Defaults();
        }
        var testHand = player.GetComponentInChildren<HeldItemController>();
        Check(testHand != null && testHand.CurrentItem == HeldItemController.Item.Pickaxe &&
            player.HeldHint == null, "Tutorial starts with pickaxe ready");
        foreach (HeldItemController.Item tool in Enum.GetValues(typeof(HeldItemController.Item)))
        {
            if (tool == HeldItemController.Item.Pickaxe) continue;
            Check(testHand.Equip(tool) && player.HeldHint.Contains("左鍵／X") &&
                testHand.transform.Cast<Transform>().Count(child => child.gameObject.activeSelf) == 1,
                "One active hand model with use instructions: " + tool);
        }
        Check(testHand.Equip(HeldItemController.Item.Pickaxe) && player.HeldHint == null,
            "Switching back clears held supply instructions");
        var fine = PlayerController.ShapeStickLook(new Vector2(.3f, .4f));
        Check(fine.magnitude < .4f && fine.magnitude > .3f &&
            Vector2.Dot(fine.normalized, new Vector2(.6f,.8f)) > .999f &&
            PlayerController.ShapeStickLook(Vector2.right) == Vector2.right &&
            PlayerController.ShapeStickLook(Vector2.zero) == Vector2.zero,
            "Stick micro-aim preserves direction, rest and maximum turn speed");
        var entry = player.transform.position;
        PlayerUtil.Teleport(player.transform, Portal("Lobby").transform.position);
        game.MarkTutorialMoved();
        float untilEntry = Time.realtimeSinceStartup + 1;
        while (Machine.Nearby == null && Time.realtimeSinceStartup < untilEntry) yield return null;
        yield return null;
        var prompt = (TMPro.TMP_Text)new SerializedObject(display).FindProperty("hint").objectReferenceValue;
        Debug.Log($"[Teaching] nearby={Machine.Nearby}, hint={prompt.text}");
        Check(Machine.Nearby == Portal("Lobby") && TutorialGuide.CurrentHint.Contains("借用探測器") &&
            prompt.text.Contains("借用探測器"),
            "Locked portal does not suppress the tutorial scanner instructions");
        PlayerUtil.Teleport(player.transform, entry);
        yield return null;
        Check(game.UseSupply(Supply.Scanner, out _) && Scan(out _) && game.Stock(Supply.Scanner) == 0 &&
            !game.UseSupply(Supply.Scanner, out _), "Borrow scanner only on request and reject overlapping scans");
        var trainingDeadline = typeof(LevelController).GetField("trainingUntil",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        trainingDeadline.SetValue(game.CurrentLevel, Time.time);
        yield return null;
        yield return null;
        Check(!Scan(out _) && TutorialGuide.CurrentHint.Contains("已到期") &&
            TutorialGuide.CurrentHint.Contains("免費再借"), "Loan expiry explains free renewal without a marker");
        Check(game.UseSupply(Supply.Scanner, out _) && Scan(out _) && game.Stock(Supply.Scanner) == 0 &&
            !game.CurrentLevel.TrainingScanExpired, "Renewing a loan resets expiry without consuming supplies");
        CheckBurial(8, gold, 1);
        var specimen = UnityEngine.Object.FindObjectsByType<Minable>().Single(m => m.Mineral == gold && !m.IsBuried);
        specimen.Hit(50, specimen.transform.position);
        var drop = game.CurrentLevel.Visit.trainingDrop;
        Check(drop != null && hud.TryScan(game.CurrentLevel, entry, out var dropPoint, out _, out var dropLabel) &&
            dropLabel == "掉落物" && dropPoint == drop.transform.position, "Tutorial tracks loose ore before the next vein");
        var ledgeCheck = CheckLedgePickup(player, drop);
        while (ledgeCheck.MoveNext()) yield return null;
        Check(game.Inventory.Count(gold) == 1 && Scan(out var nextLabel) && nextLabel != "掉落物",
            "Collecting the sample advances the scanner to a new deposit");
        var ores = Resources.Load<OreCatalog>("OreCatalog").ores;
        Check(ores.Length == 8 && ores.Distinct().Count() == 8 &&
              ores.All(ore => ore != null && ore.SellPrice > 0) && ores.Contains(gold), "Eight priced ores");
        int[] expectedHits = { 5, 5, 3, 3, 2 };
        float[] speeds = { 1f, 1.2f, 1.3f, 1.5f, 1.6f };
        for (int level = 1; level <= 5; level++)
        {
            int hits = Mathf.CeilToInt(5f / GameManager.DamageAt(level));
            Check(hits == expectedHits[level - 1] && Mathf.Approximately(GameManager.SpeedAt(level), speeds[level - 1]),
                "Mining curve Lv." + level);
        }
        var start = player.transform.position;
        PlayerUtil.Teleport(player.transform, start + Vector3.down * 50);
        yield return null;
        Check(Vector3.Distance(player.transform.position, start) < 3, "Fall rescue");
        var obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstruction.transform.position = start + new Vector3(0, 6, 0);
        Physics.SyncTransforms();
        player.RestorePose(start + Vector3.up * 5, 0, 0);
        Check(Vector3.Distance(player.transform.position, start) < 3, "Unsafe saved pose falls back to spawn");
        PlayerUtil.Teleport(player.transform, start + Vector3.up * 5);
        float until = Time.time + .35f;
        while (Time.time < until) yield return null;
        Check(Vector3.Distance(player.transform.position, start) < 3, "Embedded player rescued automatically");
        UnityEngine.Object.Destroy(obstruction);
        game.CollectOre(gold, 2);
        Check(game.EventCount == 0 && game.OreUntilEvent >= 4, "No events in tutorial");
        game.Pause();
        player.ReturnToSpawn();
        game.Resume();
        Check(game.Inventory.Count(gold) == 3, "Rescue keeps inventory");
        Check(Portal("Lobby").IsLobbyExit, "Tutorial exit guidance");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(game.ScannerSeconds == 0 && game.Stock(Supply.Scanner) == 0, "Training scanner returned at lobby");
        var recipes = UnityEngine.Object.FindObjectsByType<Machine>()
            .Select(m => new SerializedObject(m).FindProperty("recipes")).Single(r => r.arraySize > 0);
        Check(ores.Where(ore => ore.ScannerTarget).Select(ore => ore.name).OrderBy(name => name)
            .SequenceEqual(new[] { "daimond", "emerald", "gold" }), "Scanner targets only rare ore");
        int[] prices = { 15_000, 40_000, 95_000, 170_000 };
        int[] materialValues = { 10_400, 28_000, 67_000, 115_000 };
        for (int i = 0; i < 4; i++)
        {
            var costs = recipes.GetArrayElementAtIndex(i).FindPropertyRelative("ores");
            int value = 0;
            for (int j = 0; j < costs.arraySize; j++)
            {
                var cost = costs.GetArrayElementAtIndex(j);
                var ore = (OreData)cost.FindPropertyRelative("ore").objectReferenceValue;
                value += ore.SellPrice * cost.FindPropertyRelative("amount").intValue;
            }
            Check(value == materialValues[i] && value * 100 >= prices[i] * 65 && value * 100 <= prices[i] * 75, $"Craft Lv.{i + 2} saves ${prices[i] - value}");
        }
        Check(Portal("Level1").Prompt.Contains("尚未解鎖"), "Level1 locked before sale");
        Check(hud.LobbyTarget(game) == Station(Machine.MachineType.SellOre) &&
            game.LobbyGoal().Contains("賣礦機"), "Route to first sale");
        Check(game.SellAllOre() == gold.SellPrice * 3, "Guide price matches sale");
        Check(game.LobbyGoal().Contains("Esc／B 離開商店"), "Sale does not direct a new player back into the mine");
        yield return null;
        Check(game.RunGoalCount == 1 && game.SalesRevenue == 30_000, "First sale achievement and revenue");
        Check(game.TutorialCompleted && game.State == GameState.Paused, "Tutorial results");
        var tutorialPanel = UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>();
        Check(((TMPro.TMP_Text)new SerializedObject(tutorialPanel).FindProperty("summary").objectReferenceValue).text.Contains("手把 A 確認"),
            "Teaching results explain navigation and submit");
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
        Check(Portal("@last").Prompt.Contains("已封閉"), "Tutorial return sealed");
        Check(hud.LobbyTarget(game) == Portal("Level1"), "Route to unlocked first mine");
        Check(Portal("Level1").Prompt.Contains("未帶探測器"), "First mine warns before entering without a scanner");
        Portal("Level1").Interact();
        while (!Ready("Level1")) yield return null;
        CheckBurial(138, gold, 13);
        Check(!Scan(out _), "No ore overlay in first working mine");
        Check(GameHUD.SupplyStatus(game, Supply.Scanner) == "未持有", "Empty supplies never offered as equippable");
        var fog = game.CurrentLevel.Gas;
        var zone = UnityEngine.Object.FindAnyObjectByType<SafeZone>().GetComponent<Collider>().bounds;
        var fringe = zone.center + Vector3.right * (zone.extents.x + 6);
        fog.RestoreSpread(0);
        Check(fog.HasSurface && !fog.ContainsMist(zone.center) && !fog.ContainsMist(fringe) &&
              fog.ContainsMist(fringe + Vector3.right * 8), "Ground fog starts outside refuge with a clear margin");
        fog.RestoreSpread(20);
        Check(fog.ContainsMist(fringe) && !fog.ContainsMist(zone.center), "Fog advances but never enters refuge");
        game.PauseForInterruption();
        yield return null;
        Check(game.State == GameState.Paused && GameManager.HasSave, "Interruption saves and waits for manual resume");
        Check(fog.SpreadSeconds == 20, "Pause freezes fog");
        game.Resume();
        Check(Portal("Lobby").IsLobbyExit, "Level1 exit guidance");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        game.AddMoney(55_000);
        Check(hud.LobbyTarget(game) == Station(Machine.MachineType.UpgradeEquipment) &&
            game.LobbyGoal().Contains("Lv.3"), "Route to affordable upgrade");
        Check(game.TryUpgradeEquipment(), "Buy Lv.2");
        yield return null;
        Check(Portal("Level2").Prompt.Contains("尚未解鎖"), "Lv.2 insufficient");
        game.Pause();
        Check(game.TryUpgradeEquipment(), "Buy Lv.3");
        game.Resume();
        yield return null;
        Check(game.MiningDamage == 2 && Mathf.Approximately(game.MiningSpeed, 1.3f), "Upgrade applies mining stats");
        while (game.State != GameState.Paused) yield return null;
        Check(game.HasCompletedLevel(2) && game.MineNoticePending == 2 && TutorialCompleteUI.ConsumesInput,
            "Small mine completion pauses in lobby");
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
        Check(game.State == GameState.Playing && game.MineNoticePending == 0, "Continue after small mine");
        Portal("Level2").Interact();
        while (!Ready("Level2")) yield return null;
        CheckBurial(237, gold, 15);
        Check(!Scan(out _) && game.CurrentLevel.ProspectTarget == gold, "Gold objective never grants free tracking");
        Check(Mathf.Abs(game.CurrentLevel.Gas.CurrentRate - 2.2f) < .01f, "Middle mine Lv.3 has about 45 seconds of exposure");
        Check(Portal("Lobby").IsLobbyExit, "Level2 exit guidance");
        game.CollectOre(gold, 2);
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(hud.LobbyTarget(game) == Portal("Level2") && game.LobbyGoal().Contains("2/5"),
            "Route repeats middle mine for remaining gold");
        Check(game.DeliveredCount(3) == 2 && Portal("Level3").Prompt.Contains("尚未解鎖"), "Partial delivery");
        Portal("@last").Interact();
        while (!Ready("Level2")) yield return null;
        game.CollectOre(gold, 4);
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        while (game.State != GameState.Paused) yield return null;
        Check(game.HasCompletedLevel(3) && game.Inventory.Count(gold) == 1 && game.MineNoticePending == 3,
            "Middle mine completion keeps surplus and opens results");
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
        Check(game.State == GameState.Playing && game.MineNoticePending == 0, "Continue after middle mine");
        Check(hud.LobbyTarget(game) == Station(Machine.MachineType.SellOre) && game.LobbyGoal().Contains("氧氣瓶")
            && Portal("Level3").Prompt.Contains("氧氣瓶"), "Warn and route to oxygen before final mine");
        Station(Machine.MachineType.SellOre).Interact();
        Check(GameHUD.PurchaseHint(game, Supply.Charge).Contains("不足再買氧氣瓶") &&
            !GameHUD.PurchaseHint(game, Supply.Oxygen).Contains("不足再買氧氣瓶"), "Warn before spending the oxygen reserve");
        Check(game.BuySupply(Supply.Oxygen, out _) && game.BuySupply(Supply.Oxygen, out _), "Budget two oxygen bottles for separate visits");
        ShopUI.Instance.Close();
        Check(hud.LobbyTarget(game) == Portal("Level3"), "Route advances to final mine");
        Portal("Level3").Interact();
        while (!Ready("Level3")) yield return null;
        CheckBurial(500, gold, 40);
        Check(Portal("Lobby").IsLobbyExit, "Level3 exit guidance");
        game.ReportPlayerDeath();
        Check(game.State == GameState.GasKnockout && game.Inventory.TotalCount == 0, "Gas knockout");
        while (!TutorialCompleteUI.ConsumesInput || !UnityEngine.Object.FindAnyObjectByType<GameplayHUD>().ReadyForDeathPanel)
            yield return null;
        yield return null;
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().RetryTutorial();
        Check(game.State == GameState.Playing && Time.timeScale == 1f, "Resume after gas");
        Check(GasSource.ActiveCount == 3, "Three gas sources");
        var gas = game.CurrentLevel.Gas;
        Check(Mathf.Abs(gas.CurrentRate - (game.BreezeSeconds > 0 ? 2.97f : 5.94f)) < .01f, "Large mine Lv.3 has about 17 seconds before closing valves");
        float before = gas.SecondsRemaining;
        var origin = PlayerUtil.GetPlayer().position;
        var nearestValve = GasSource.Nearest(origin);
        Check(nearestValve != null && UnityEngine.Object.FindObjectsByType<GasSource>().All(v =>
            (v.transform.position - origin).sqrMagnitude >= (nearestValve.transform.position - origin).sqrMagnitude),
            "Guide points at the closest live valve");
        nearestValve.Seal();
        Check(game.SealedCount == 0 && game.Stock(Supply.Oxygen) == 2 && game.NeedsOxygen, "First valve requires active protection even with stock");
        Check(game.UseSupply(Supply.Oxygen, out _), "Activate first bottle");
        var walk = WalkToValve(nearestValve);
        while (walk.MoveNext()) yield return null;
        var oxygenClock = typeof(GameManager).GetField("journal", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(game);
        oxygenClock.GetType().GetField("oxygen").SetValue(oxygenClock, 0f);
        GasSource.Nearest(origin).Seal();
        Check(game.SealedCount == 1 && game.Stock(Supply.Oxygen) == 1 && GasSource.ActiveCount == 2,
            "Carrying an unused oxygen bottle cannot close the second valve");
        Check(GasSource.Nearest(origin) != nearestValve, "Guide skips a sealed valve");
        Check(gas.SecondsRemaining > before && before > 0, "Valve extends gas countdown");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Portal("@last").Interact();
        while (!Ready("Level3")) yield return null;
        Check(GasSource.ActiveCount == 2, "Valve remains sealed after lobby visit");
        game.CollectOre(gold, 7);
        int savedMoney = game.Money;
        int events = game.EventCount;
        int nextEvent = game.OreUntilEvent;
        Check(events >= 1 && game.Knockouts == 1 && game.OreLost == 1, "Random event and casualty totals");
        game.Pause();
        float elapsed = game.ActiveSeconds;
        yield return null;
        Check(game.ActiveSeconds == elapsed, "Pause excludes play time");
        game.Resume();
        CheckBurial(500, gold, 40);
        var exposed = UnityEngine.Object.FindObjectsByType<Minable>().Single(p => p.Mineral == gold && !p.IsBuried);
        exposed.Hit(50, exposed.transform.position);
        var visit = game.CurrentLevel.Visit;
        int seed = visit.seed;
        int remaining = UnityEngine.Object.FindObjectsByType<Minable>().Sum(p => p.BuriedCount);
        var miner = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        var pose = miner.transform.position + Vector3.up * .4f;
        miner.RestorePose(pose, 133f, 19f);
        game.CurrentLevel.Gas.AddGas(.55f);
        game.CurrentLevel.Gas.RestoreSpread(17);
        Check(visit.ores.Count == 1 && visit.ores[0].dropped && visit.layout == 1 && visit.stones.Count == 3, "Terrain and loose ore captured");
        Check(game.SaveRun() && GameManager.HasSave, "Write save");
        Check(GameManager.SavePreview().Contains("大礦坑") && GameManager.SavePreview().Contains("Lv.3") && GameManager.SavePreview().Contains("閥門 1/2"), "Menu shows current save and valve progress");
        Check(game.GoalProgress(2) == 1 && game.GoalProgress(5) > 0 && game.GoalProgress(5) < 1, "Goal progress bars");
        game.ResetRun();
        SceneManager.LoadScene("MainMenu");
        while (!Ready("MainMenu")) yield return null;
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
        menu.StartGame();
        menu.QuitGame();
        menu.StartGame();
        Check(GameManager.HasSave && game.Inventory.TotalCount == 0, "Cancel overwrite");
        menu.StartGame();
        while (!Ready("Level3")) yield return null;
        Check(game.CurrentLevel.Gas.SpreadSeconds >= 17 && game.CurrentLevel.Gas.SpreadSeconds < 22,
              "Reload retains fog front");
        var loadedMiner = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        Debug.Log($"[Pose] saved={pose}, restored={loadedMiner.transform.position}, tilt={loadedMiner.Pitch}, gas={game.CurrentLevel.Gas.Normalized}");
        Check(Vector3.Distance(loadedMiner.transform.position, pose) < 1f &&
              Mathf.Abs(loadedMiner.Pitch - 19f) < .1f && game.CurrentLevel.Gas.Normalized > .3f,
              "Restore position, look and gas");
        Check(game.CurrentLevel.Visit.seed == seed &&
              UnityEngine.Object.FindObjectsByType<Minable>().Sum(p => p.BuriedCount) == remaining &&
              !UnityEngine.Object.FindObjectsByType<Minable>().Any(p => p.Mineral == gold && !p.IsBuried) &&
              UnityEngine.Object.FindObjectsByType<OrePickup>().Count(p => p.Ore == gold) == 1,
              "Seed, broken stone, depleted ore and single loose pickup survive reload");
        Check(game.Money == savedMoney && game.Inventory.Count(gold) == 7 && game.DeliveredCount(3) == 5 &&
              game.EquipmentLevel == 3 && game.HasCompletedLevel(3) && GasSource.ActiveCount == 2,
              "Menu restores inventory, progress and valves");
        Check(game.EventCount == events && game.OreUntilEvent == nextEvent && game.SalesRevenue == 30_000 &&
              game.Knockouts == 1 && game.OreLost == 1, "Journal restored without reroll or payout");
        Check(game.NeedsOxygen && game.UseSupply(Supply.Oxygen, out _) && !game.NeedsOxygen,
            "Pressure restriction survives reload and active oxygen clears it");
        foreach (var source in UnityEngine.Object.FindObjectsByType<GasSource>())
        {
            walk = WalkToValve(source);
            while (walk.MoveNext()) yield return null;
        }
        Check(GasSource.ActiveCount == 0 && GasSource.Nearest(origin) == null, "Valves sealed and guide hidden");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Portal("Level3").Interact();
        while (!Ready("Level3")) yield return null;
        yield return null;
        var clearMine = game.CurrentLevel.Gas;
        clearMine.RestoreSpread(90);
        Check(GasSource.ActiveCount == 0 && !clearMine.InMist && !clearMine.ContainsMist(origin),
              "All three valves keep the final mine clear on re-entry");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(game.SaveRun(), "Save in lobby");
        game.ResetRun();
        SceneManager.LoadScene("MainMenu");
        while (!Ready("MainMenu")) yield return null;
        menu = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
        menu.StartGame();
        menu.StartGame();
        while (!Ready("Lobby")) yield return null;
        Check(game.LastMineScene == "Level3" && game.HasCompletedLevel(3), "Restore lobby");
        Machine Station(Machine.MachineType type) => UnityEngine.Object.FindObjectsByType<Machine>()
            .Single(machine => new SerializedObject(machine).FindProperty("type").enumValueIndex == (int)type);
        game.AddMoney(game.Debt);
        Check(hud.LobbyTarget(game) == Station(Machine.MachineType.RepayDebt), "Route to final payment");
        int debtBefore = game.Debt;
        int cashBefore = game.Money;
        Station(Machine.MachineType.RepayDebt).Interact();
        Check(ShopUI.IsOpen && game.Debt == debtBefore && game.Money == cashBefore,
            "Payment preview does not debit the player");
        void CheckTerminalIsolation(string name)
        {
            int balance = game.Money;
            int stock = game.Stock(Supply.Antidote);
            game.GetComponent<GameHUD>().OpenCounter();
            Check(balance >= GameManager.Products[(int)Supply.Antidote].price && ShopUI.IsOpen &&
                  !GameHUD.SuppliesOpen && !game.BuySupply(Supply.Antidote, out _) &&
                  game.Stock(Supply.Antidote) == stock && game.Money == balance,
                  name + " blocks supply purchases without changing cash or stock");
        }
        CheckTerminalIsolation("Repayment");
        ShopUI.Instance.ConfirmPayment();
        Check(!ShopUI.IsOpen && game.Money == cashBefore - debtBefore, "Final payment closes terminal");
        yield return null;
        Check(!GameManager.HasSave, "Finished game no longer offered");
        Check(game.State == GameState.Victory && game.HasCompletedLevel(4) && TutorialCompleteUI.ConsumesInput, "Victory");
        Check(game.Wins == 1 && game.Score == 89 && game.Rank == "A", "Victory rating and record");
        game.Win();
        Check(game.Wins == 1 && game.BestRun.Contains(30_000.ToString("N0")), "Victory recorded exactly once");
        int lifetime = game.UnlockedCount;
        Check(lifetime == 6 && game.RunGoalCount == 6 && game.ResultsPage(2).Contains("重獲自由"),
            "Victory awards and results");
        var results = UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>();
        var summary = (TMPro.TMP_Text)new SerializedObject(results).FindProperty("summary").objectReferenceValue;
        for (int page = 0; page < 3; page++)
        {
            Check(summary.text == game.ResultsPage(page), "Results page " + page);
            results.ContinueGame();
            yield return null;
        }
        results.RetryTutorial();
        while (!Ready("Tutorial")) yield return null;
        Check(game.HighestLevelReached == 1 && game.DeliveredCount(3) == 0 && game.Debt > 0 &&
              !game.TutorialCompleted && !game.TutorialManualOpened && game.EquipmentLevel == 1, "New run");
        Check(game.UnlockedCount == lifetime && game.RunGoalCount == 0 && game.EventCount == 0 &&
            game.Wins == 1 && game.SalesRevenue == 0 && game.Knockouts == 0, "New run retains profile only");
        game.CollectOre(gold, 2);
        Check(game.SaveRun(), "Save before overwrite");
        game.ResetRun();
        SceneManager.LoadScene("MainMenu");
        while (!Ready("MainMenu")) yield return null;
        menu = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
        menu.StartGame();
        menu.QuitGame();
        menu.QuitGame();
        while (!Ready("Tutorial")) yield return null;
        yield return null;
        game.ResetRun();
        Check(game.TryContinue(out string savedScene) && savedScene == "Tutorial" &&
              game.TotalOreCollected == 0 && game.Inventory.TotalCount == 0, "Confirm overwrite");
        // Isolated batch save, never the player profile.
        string path = (string)typeof(GameManager).GetProperty("SavePath",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        System.IO.File.WriteAllText(path, @"{""version"":1,""scene"":""Tutorial"",""lastMine"":""Tutorial"",""money"":75,""debt"":8500,""equipment"":1,""highest"":1,""completed"":[],""valves"":[],""inventory"":[]}");
        Check(game.TryContinue(out _) && game.Debt == 500_000 && game.Money == 12_500 && game.EventCount == 0,
            "Legacy save retains the fraction repaid and converts wallet");

        // Exercise each persisted event deterministically, including the exact
        // pickup threshold. These fixtures are only written to the batch slot.
        for (int kind = 0; kind < 4; kind++)
        {
            string fixture = @"{""version"":2,""scene"":""Level1"",""lastMine"":""Level1"",""debt"":4500,
                ""equipment"":5,""collected"":49,""highest"":2,""completed"":[1,2],""valves"":[],""inventory"":[],
                ""journal"":{""untilEvent"":2,""nextEvent"":EVENT}}";
            System.IO.File.WriteAllText(path, fixture.Replace("EVENT", kind.ToString()));
            Check(game.TryContinue(out string mine), "Event fixture " + kind);
            SceneManager.LoadScene(mine);
            yield return null;
            while (!Ready("Level1")) yield return null;
            var mineGas = game.CurrentLevel.Gas;
            float normalRate = mineGas.CurrentRate;
            float normalSpeed = game.MiningSpeed;
            game.CollectOre(gold, 1);
            Check(game.EventCount == 0 && game.OreUntilEvent == 1, "Event waits for threshold");
            game.CollectOre(gold, 1);
            Check(game.EventCount == 1 && game.OreUntilEvent >= 4 && game.OreUntilEvent <= 7 &&
                  game.Stock(Supply.Antidote) == (kind == 3 ? 1 : 0) &&
                  game.Money == (kind == 0 ? 2_000 : 0) &&
                  Mathf.Approximately(game.MiningSpeed, normalSpeed * (kind == 1 ? 1.5f : 1f)) &&
                  Mathf.Approximately(mineGas.CurrentRate, normalRate * (kind == 2 ? .5f : 1f)),
                  "Event effect " + kind);
            Check(game.UnlockedCount == 8, "All eight achievements reachable");
        }

        Check(game.Stock(Supply.Antidote) == 1, "Supply cache grants a free antidote");
        System.IO.File.WriteAllText(path, @"{""version"":2,""scene"":""Level1"",""lastMine"":""Level1"",""debt"":4500,
            ""equipment"":5,""highest"":2,""completed"":[1,2],""valves"":[],""inventory"":[],
            ""journal"":{""untilEvent"":2,""nextEvent"":3,""stock"":[5]}}");
        Check(game.TryContinue(out var cacheMine), "Full supply cache fixture");
        SceneManager.LoadScene(cacheMine);
        yield return null;
        while (!Ready("Level1")) yield return null;
        game.CollectOre(gold, 2);
        Check(game.Stock(Supply.Antidote) == 5 && game.BreezeSeconds == 20 && game.EventCount == 1,
            "Full supply cache substitutes ventilation without exceeding capacity");
        System.IO.File.WriteAllText(path, @"{""version"":2,""scene"":""Level1"",""lastMine"":""Level1"",""debt"":4500,
            ""equipment"":5,""highest"":2,""completed"":[1,2],""valves"":[],""inventory"":[],""journal"":{}}");
        Check(game.TryContinue(out var shopFixtureScene), "Legacy run before shop");
        SceneManager.LoadScene(shopFixtureScene);
        yield return null;
        while (!Ready("Level1")) yield return null;
        game.CollectOre(gold, 2);
        // Exercise the real shop and backpack in an isolated run.
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(game.Stock(Supply.Insurance) == 0 && !game.BuySupply(Supply.Antidote, out _), "Old save starts empty, purchase requires shop");
        var shop = ShopUI.Instance;
        var shopFields = new SerializedObject(shop);
        var salePage = (GameObject)shopFields.FindProperty("salePage").objectReferenceValue;
        var workshopPage = (GameObject)shopFields.FindProperty("workshopPage").objectReferenceValue;

        Station(Machine.MachineType.UpgradeEquipment).Interact();
        int bagBefore = game.Inventory.TotalCount;
        shop.Sell();
        Check(workshopPage.activeInHierarchy && !salePage.activeSelf && bagBefore > 0 &&
            game.Inventory.TotalCount == bagBefore, "Workshop hides and blocks mineral sales");
        game.GetComponent<GameHUD>().OpenCounter();
        game.GetComponent<GameHUD>().CloseCounter();
        Check(workshopPage.activeInHierarchy && !salePage.activeSelf, "Supplies returns to workshop");
        shop.Close();
        Station(Machine.MachineType.SellOre).Interact();
        Check(salePage.activeInHierarchy && !workshopPage.activeSelf, "Sale machine opens mineral sales only");
        Check(GameManager.SavePreview().Contains("交易大廳"), "Arrival autosaves the lobby before any purchase");
        shop.Sell(); // The preceding event fixture collected two gold.
        Check(GameManager.SavePreview().Contains(game.Money.ToString("N0")) && game.Money == 20_000 &&
            game.Inventory.TotalCount == 0, "Sale saved immediately without waiting for the timer");
        game.TrySpend(game.Money);
        Check(!game.BuySupply(Supply.Insurance, out _) && game.Money == 0, "Insufficient funds do not issue a policy");
        Check(GameHUD.PurchaseHint(game, Supply.Oxygen).Contains(15_000.ToString("N0")) &&
            GameHUD.PurchaseHint(game, (Supply)(-1)) == "", "Counter hint shows oxygen shortfall and ignores invalid selection");
        game.AddMoney(150_000);
        Check(GameHUD.PurchaseHint(game, Supply.Scanner).Contains(144_000.ToString("N0")) &&
              game.Money == 150_000 && game.Stock(Supply.Scanner) == 0, "First scanner preview changes neither money nor stock");
        var shopPad = InputSystem.AddDevice<Gamepad>();
        try
        {
            InputSystem.QueueStateEvent(shopPad, new GamepadState().WithButton(GamepadButton.RightShoulder));
            yield return null;
            Check(GameHUD.SuppliesOpen && ShopUI.IsOpen && game.State == GameState.Paused, "RB opens shop supplies");
            InputSystem.QueueStateEvent(shopPad, new GamepadState().WithButton(GamepadButton.South));
            yield return null;
            Check(GameHUD.PurchaseHint(game, Supply.Antidote).Contains("再買一件後剩"), "Repeat preview is explicitly separate from receipt");
            Check(game.Stock(Supply.Antidote) == 1 && game.Money == 148_000, "A buys exactly one item");
            InputSystem.QueueStateEvent(shopPad, new GamepadState().WithButton(GamepadButton.East));
            yield return null;
            Check(!GameHUD.SuppliesOpen && ShopUI.IsOpen, "B returns to shop without resuming");
        }
        finally { InputSystem.RemoveDevice(shopPad); }
        foreach (var item in new[] { Supply.Oxygen, Supply.Charge, Supply.Scanner, Supply.Return, Supply.Insurance })
            Check(game.BuySupply(item, out _), "Buy " + item);
        Check(game.SupplyPrice(Supply.Scanner) == 25_000, "Scanner discount ends after first purchase");
        Check(GameHUD.PurchaseHint(game, Supply.Scanner).Contains(2_000.ToString("N0")) &&
              GameHUD.PurchaseHint(game, Supply.Insurance).Contains("有效保單"), "Preview reflects regular price and existing policy");
        Check(game.Money == 27_000 && !game.BuySupply(Supply.Insurance, out _) && game.Money == 27_000,
            "Six product prices and duplicate policy protection");
        for (int n = 1; n < 5; n++) game.BuySupply(Supply.Antidote, out _);
        Check(GameHUD.PurchaseHint(game, Supply.Antidote).Contains("上限"), "Counter hint shows full stacks");
        Check(GameHUD.PurchaseHint(game, Supply.Scanner).Contains("再買一件還差") && GameHUD.PurchaseHint(game, Supply.Scanner).Contains(6_000.ToString("N0")), "Discounted scanner receipt never looks like a failed purchase");
        Check(!game.BuySupply(Supply.Antidote, out _) && game.Money == 19_000 && game.Stock(Supply.Antidote) == 5,
            "Stack cap does not charge");
        ShopUI.Instance.Close();
        game.Inventory.Add(gold, 1);
        Check(game.SellAllOre() == 10_000 && game.Stock(Supply.Antidote) == 5 &&
              !game.UseSupply(Supply.Oxygen, out _), "Selling excludes supplies and lobby blocks use");
        Portal("Level1").Interact();
        while (!Ready("Level1")) yield return null;
        var exposure = game.CurrentLevel.Gas;
        exposure.ResetGas();
        Check(!Scan(out _) && game.Stock(Supply.Scanner) == 1, "Unused scanner grants no direction, dot or depth");
        Check(!game.UseSupply(Supply.Antidote, out _) && game.Stock(Supply.Antidote) == 5, "No antidote wasted");
        exposure.AddGas(.8f);
        Check(game.UseSupply(Supply.Antidote, out _) && Mathf.Approximately(exposure.Normalized, .3f), "Antidote reduces 50 points");
        Check(game.UseSupply(Supply.Oxygen, out _) && game.UseSupply(Supply.Scanner, out _) &&
            game.OxygenSeconds == 20 && game.ScannerSeconds == 60, "Timed supplies activate");
        game.Pause();
        yield return null;
        Check(game.OxygenSeconds == 20 && game.ScannerSeconds == 60, "Pause freezes timed supplies");
        Check(GameHUD.SupplyStatus(game, Supply.Scanner) == "生效中" &&
            GameHUD.SupplyStatus(game, Supply.Charge) == "可裝備" &&
            GameHUD.SupplyStatus(game, Supply.Insurance) == "已投保", "Supply labels reflect timers, equipment and coverage");
        game.Resume();
        var miner11 = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        Vector3 rock = default;
        float distance11 = float.PositiveInfinity;
        int layers11 = 0;
        foreach (var part in UnityEngine.Object.FindObjectsByType<Minable>())
            part.ClosestCover(miner11.transform.position, null, ref distance11, ref rock, ref layers11, true);
        Check(distance11 < float.PositiveInfinity && Scan(out string rare) && rare == "稀有礦", "Scanner locates rare ore");
        // Set a reproducible downward aim independent of spawn recovery or cliff clearance.
        PlayerUtil.Teleport(miner11.transform, rock + Vector3.up * .6f);
        var chargeView = miner11.GetComponentInChildren<Camera>().transform;
        chargeView.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        Physics.SyncTransforms();
        var oreTarget = UnityEngine.Object.FindObjectsByType<Minable>().Where(m => m.Mineral != null)
            .OrderBy(m => (m.transform.position - rock).sqrMagnitude).First();
        Debug.Log($"[Charge] nearest ore={oreTarget.transform.position} active={oreTarget.gameObject.activeInHierarchy}");
        bool blasted = game.UseSupply(Supply.Charge, out var blastMessage);
        Debug.Log($"[Charge] {blastMessage} point={rock}, view={chargeView.position} rock={game.CurrentLevel.Visit.stones.Count} ores={game.CurrentLevel.Visit.ores.Count} dropped={game.CurrentLevel.Visit.ores.Count(o => o.dropped)}");
        Check(blasted && game.CurrentLevel.Visit.stones.Count > 3 &&
            game.CurrentLevel.Visit.ores.Any(edit => edit.dropped) && game.Stock(Supply.Charge) == 0,
            "Aimed three-metre charge breaks rock and releases buried ore");
        Check(game.UseSupply(Supply.Return, out _), "Return device consumed");
        while (!Ready("Lobby")) yield return null;
        float held = game.ScannerSeconds;
        yield return null;
        Check(GameManager.SavePreview().Contains("交易大廳") &&
            System.IO.File.ReadAllText(path).Contains(@"""scene"":""Lobby"""), "Emergency return checkpoints the destination");
        Check(held == game.ScannerSeconds && held > 0 && game.SaveRun(), "Lobby freezes clocks and saves stock");
        game.ResetRun();
        Check(game.Stock(Supply.Insurance) == 0 && game.ScannerSeconds == 0, "New run clears supplies");
        SceneManager.LoadScene("MainMenu");
        while (!Ready("MainMenu")) yield return null;
        menu = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
        menu.StartGame();
        menu.StartGame();
        while (!Ready("Lobby")) yield return null;
        Check(game.Stock(Supply.Antidote) == 4 && game.Stock(Supply.Return) == 0 &&
            game.ScannerSeconds == held && game.OxygenSeconds > 0 && game.Stock(Supply.Insurance) == 1,
            "Stock, insurance and timers survive reload");
        Portal("Level1").Interact();
        while (!Ready("Level1")) yield return null;
        Check(game.SupplyPrice(Supply.Scanner) == 25_000 && Scan(out _), "Reload preserves active scan and first-purchase history");
        var clock = typeof(GameManager).GetField("journal", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(game);
        clock.GetType().GetField("scanner").SetValue(clock, .01f);
        float endScan = Time.realtimeSinceStartup + 1f;
        while (game.ScannerSeconds > 0 && Time.realtimeSinceStartup < endScan) yield return null;
        Debug.Log($"[Scan] On expiry remaining={game.ScannerSeconds}, state={game.State}, scale={Time.timeScale}");
        Check(game.ScannerSeconds == 0 && !Scan(out _), "Scanner expiry immediately clears cached cover and dot");
        game.ReportPlayerDeath();
        Check(game.Stock(Supply.Insurance) == 1 && game.OreLostOnDeath == 0, "Empty bag keeps policy");
        game.RecoverFromGas();
        var coal = ores.Single(o => o.name == "coal");
        game.Inventory.Add(coal, 3);
        game.Inventory.Add(gold, 2);
        game.ReportPlayerDeath();
        Check(game.OreLostOnDeath == 2 && game.InsuredLastTime == 3 && game.Inventory.Count(gold) == 2 &&
              game.Inventory.Count(coal) == 1 && game.Stock(Supply.Insurance) == 0, "Policy retains highest value half rounded up");
        game.RecoverFromGas();
        game.ReportPlayerDeath();
        Check(game.Inventory.TotalCount == 0 && game.OreLostOnDeath == 3 && game.Stock(Supply.Antidote) == 4,
              "Policy cannot pay twice, supplies survive");
        game.RecoverFromGas();

        string early = @"{""version"":2,""scene"":""Level3"",""lastMine"":""Level3"",""money"":4500,""debt"":4500,
            ""equipment"":3,""highest"":4,""completed"":[1,2,3],""valves"":[],""inventory"":[],""journal"":{}}";
        string legacy = early.Replace(@"""version"":2", @"""version"":3,""originalDebt"":4500,
            ""visit"":{""seed"":12345,""stones"":[],""ores"":[]}");
        System.IO.File.WriteAllText(path, legacy);
        Check(game.TryContinue(out string oldMine), "Read batch 9 mine without layout field");
        SceneManager.LoadScene(oldMine);
        while (!Ready("Level3")) yield return null;
        yield return null;
        var oldChunks = UnityEngine.Object.FindObjectsByType<Minable>();
        int oldLayers = 0;
        float nearest = float.PositiveInfinity;
        Vector3 oldCover = default;
        foreach (var part in oldChunks)
            part.ClosestCover(Vector3.zero, gold, ref nearest, ref oldCover, ref oldLayers);
        Check(game.CurrentLevel.Visit.layout == 0 && game.CurrentLevel.Visit.seed == 12345 &&
              oldChunks.Sum(p => p.BuriedCount) == 500 && oldLayers == 1,
              "Legacy Level3 retains seed, quantity and shallow gold");
        game.ResetRun();
        SceneManager.LoadScene("MainMenu");
        while (!Ready("MainMenu")) yield return null;
        System.IO.File.WriteAllText(path + ".bak", early);
        System.IO.File.WriteAllText(path, early.Replace(@"""equipment"":3", @"""equipment"":99"));
        Check(GameManager.SavePreview().Contains("Lv.3") && game.TryContinue(out _) && game.EquipmentLevel == 3,
              "Invalid equipment falls back in preview and continue");
        System.IO.File.WriteAllText(path, early.Replace(@"""inventory"":[]", @"""inventory"":[{""ore"":""MissingOre"",""count"":1}]"));
        Check(game.TryContinue(out _) && game.Inventory.TotalCount == 0, "Unknown ore falls back to backup");
        System.IO.File.WriteAllText(path, early.Replace(@"""journal"":{}", @"""journal"":{""oxygen"":-1}").Replace(@"""money"":4500", @"""money"":0"));
        Check(game.TryContinue(out _) && game.Money == 750_000, "Invalid timer restores the valid backup");
        System.IO.File.WriteAllText(path, early.Replace(@"""inventory"":[]",
            @"""inventory"":[{""ore"":""gold"",""count"":2147483647},{""ore"":""coal"",""count"":1}]"));
        Check(game.TryContinue(out _) && game.Inventory.TotalCount == 0, "Overflowing ore totals fall back safely");
        System.IO.File.WriteAllText(path, "{}");
        Check(game.TryContinue(out _) && game.Debt == 750_000, "Fallback preserves v2 principal and buying power");
        game.RepayDebt(0);
        SceneManager.LoadScene("Level3");
        while (!Ready("Level3")) yield return null;
        yield return null;
        Check(game.State == GameState.Playing && game.Debt == 0, "Early repayment cannot skip final mine");
        // A v2 continue writes its first v4 autosave in LateUpdate on scene entry.
        Check(System.IO.File.ReadAllText(path).Contains(@"""version"":4") &&
              System.IO.File.ReadAllText(path + ".bak") == early,
              "First repair does not replace valid backup with corrupt primary");
        Check(game.SaveRun() && GameManager.HasSave, "Repaired slot remains writable");
        UnityEngine.Object.FindAnyObjectByType<GasSource>().Seal();
        yield return null;
        Check(game.State == GameState.Playing && game.SealedCount == 0 && !game.FinalGoalMet, "No free first valve after early payment");
        UnityEngine.Object.FindAnyObjectByType<GasSource>().Seal();
        yield return null;
        Check(game.State == GameState.Playing && game.SealedCount == 0 && game.MissingBottle && !game.FinalGoalMet,
            "Early repayment and zero supplies cannot bypass pressure");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(hud.LobbyTarget(game) == Portal("Level1") && game.LobbyGoal().Contains("15,000"),
              "Cashless route points to safe mine and actual oxygen shortfall");
        game.Inventory.Add(gold, 1);
        Station(Machine.MachineType.SellOre).Interact();
        ShopUI.Instance.Sell();
        Check(!game.BuySupply(Supply.Oxygen, out _) && game.Money == 10_000 && game.LobbyGoal().Contains("5,000"),
              "One gold cannot buy oxygen and a declined purchase costs nothing");
        game.Inventory.Add(gold, 1);
        ShopUI.Instance.Sell();
        Check(game.BuySupply(Supply.Oxygen, out _), "Cashless player can sell ore for oxygen after early repayment");
        ShopUI.Instance.Close();
        Portal("Level3").Interact();
        while (!Ready("Level3")) yield return null;
        Check(game.UseSupply(Supply.Oxygen, out _), "Emergency purchase usable in mine");
        UnityEngine.Object.FindAnyObjectByType<GasSource>().Seal();
        yield return null;
        Check(game.SealedCount == 1 && game.State == GameState.Playing, "One protected valve is insufficient");
        UnityEngine.Object.FindAnyObjectByType<GasSource>().Seal();
        yield return null;
        Check(game.State == GameState.Victory && game.SealedCount == 2, "Oxygen, two valves and early repayment win");

        game.ResetRun();
        System.IO.File.WriteAllText(path, early.Replace(@"""scene"":""Level3""", @"""scene"":""Lobby""")
            .Replace(@"""money"":4500", @"""money"":0"));
        System.IO.File.WriteAllText(path, System.IO.File.ReadAllText(path).Replace(@"""equipment"":3", @"""equipment"":1"));
        Check(game.TryContinue(out string tradeScene) && tradeScene == "Lobby", "Active run for terminal checkpoint tests");
        SceneManager.LoadScene(tradeScene);
        while (!Ready("Lobby")) yield return null;
        var copper = ores.Single(ore => ore.name == "copper");
        var iron = ores.Single(ore => ore.name == "iron");
        game.Inventory.Add(copper, 4);
        game.AddMoney(15_000);
        Station(Machine.MachineType.CraftEquipment).Interact();
        CheckTerminalIsolation("Fabricator");
        ShopUI.Instance.ConfirmCraft();
        Check(game.EquipmentLevel == 1 && game.Inventory.Count(copper) == 4,
            "Missing iron preserves the copper");
        game.Inventory.Add(iron, 1);
        ShopUI.Instance.Close();
        // Tick drives this iterator manually. WaitForSecondsRealtime would
        // advance just one tick, before the station's game-time cooldown.
        float readyAt = Time.time + .5f;
        while (Time.time < readyAt) yield return null;
        Station(Machine.MachineType.CraftEquipment).Interact();
        Check(ShopUI.IsOpen && game.EquipmentLevel == 1 && game.Inventory.TotalCount == 5,
            "Entering the fabricator shows a preview");
        ShopUI.Instance.ConfirmCraft();
        Check(GameManager.SavePreview().Contains("Lv.2") && System.IO.File.ReadAllText(path).Contains(@"""inventory"":[]"),
            "Craft saved both the new level and material deduction");
        Check(game.EquipmentLevel == 2 && game.Inventory.TotalCount == 0,
            "Confirmed fabrication consumes the displayed recipe once");
        ShopUI.Instance.Close();
        Station(Machine.MachineType.UpgradeEquipment).Interact();
        var advice = (TMPro.TMP_Text)new SerializedObject(ShopUI.Instance).FindProperty("dialogue").objectReferenceValue;
        game.GetComponent<GameHUD>().OpenCounter();
        Check(GameHUD.SuppliesOpen && game.BuySupply(Supply.Antidote, out _), "Workshop offers supplies");
        game.GetComponent<GameHUD>().CloseCounter();
        Check(advice.text.Contains((game.NextUpgradeCost - game.Money).ToString("N0")),
            "Workshop refreshes remaining cost after supply purchases");
        game.AddMoney(game.NextUpgradeCost);
        ShopUI.Instance.Upgrade();
        Check(game.EquipmentLevel == 3 && GameManager.SavePreview().Contains("Lv.3"), "Cash upgrade saved immediately");
        ShopUI.Instance.Close();
        Station(Machine.MachineType.RepayDebt).Interact();
        int partial = game.Money;
        int remainingDebt = game.Debt - partial;
        ShopUI.Instance.ConfirmPayment();
        ShopUI.Instance.Close();
        game.ResetRun();
        Check(partial > 0 && game.TryContinue(out _) && game.Debt == remainingDebt && game.Money == 0 &&
            game.EquipmentLevel == 3 && game.Inventory.TotalCount == 0 && game.Stock(Supply.Antidote) == 1,
            "Immediate reload retains partial payment, supplies, equipment and used materials");

        game.ResetRun();
        SceneManager.LoadScene("Level2");
        while (!Ready("Level2") || game.CurrentLevel == null) yield return null;
        game.Inventory.Add(gold, 5);
        game.CurrentLevel.DepositDeliveryOre(game);
        while (game.State != GameState.Paused) yield return null;
        Check(game.MineNoticePending == 3 && game.HasCompletedLevel(3) &&
            game.HighestLevelReached == 4 && Ready("Level2"), "In-mine hand-in waits for confirmation");
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
        while (!Ready("Level3")) yield return null;
        Check(game.MineNoticePending == 0 && game.State == GameState.Playing,
            "Continue from the mine enters the unlocked mine");

        game.ResetRun();
        SceneManager.LoadScene("Tutorial");
        while (!Ready("Tutorial") || game.CurrentLevel == null) yield return null;
        game.CollectOre(gold, 3);
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        game.SellAllOre();
        yield return null;
        Check(!game.TutorialCompleted && game.LobbyGoal().Contains("礦工手冊"),
            "Selling without opening the manual keeps the tutorial active");
        game.MarkTutorialManualOpened();
        game.ResetRun();
        Check(game.TryContinue(out var manualScene) && manualScene == "Lobby" && game.TutorialManualOpened,
            "Opening the manual checkpoints the task before resuming");

        var run = EarnVictory(game, gold);
        while (run.MoveNext()) yield return null;
    }

    // Accelerate walking and swings only. The generated deposits, pickups, sale prices,
    // stock, unlocks and debt are real. Never seed this run with money or inventory.
    static IEnumerator EarnVictory(GameManager game, OreData gold)
    {
        game.ResetRun();
        SceneManager.LoadScene("Tutorial");
        yield return null;
        while (!Ready("Tutorial") || game.CurrentLevel == null) yield return null;
        Check(game.Money == 0 && game.Debt == 1_000_000 && game.Inventory.TotalCount == 0,
            "Earned run starts empty with full debt");
        game.MarkTutorialManualOpened();
        int swings = 0;
        int Health(Minable block) => new SerializedObject(block).FindProperty("maxHealth").intValue;
        foreach (string mine in new[] { "Tutorial", "Level1", "Level2", "Level3" })
        {
            if (mine != "Tutorial")
            {
                Portal(mine).Interact();
                while (!Ready(mine) || game.CurrentLevel == null) yield return null;
            }
            if (mine == "Level1") Check(game.UseSupply(Supply.Scanner, out _), "Earned scanner works");
            if (mine == "Level3")
            {
                Check(game.UseSupply(Supply.Oxygen, out _), "Earned oxygen works");
                foreach (var valve in UnityEngine.Object.FindObjectsByType<GasSource>())
                {
                    var walk = WalkToValve(valve);
                    while (walk.MoveNext()) yield return null;
                }
            }
            var parts = UnityEngine.Object.FindObjectsByType<Minable>();
            var chunks = parts.Where(m => m.IsVoxelChunk).ToArray();
            var ores = parts.Where(m => m.Mineral != null && m.IsBuried)
                .OrderByDescending(m => m.Mineral.SellPrice).ToArray();
            int count = 0;
            int initial = game.TotalOreCollected;
            yield return null;
            foreach (var ore in ores)
            {
                if (mine == "Tutorial" && count == 3 ||
                    mine == "Level1" && game.Inventory.GetTotalValue() >= 70_000 ||
                    mine == "Level2" && game.DeliveredCount(3) + game.Inventory.Count(gold) >= 5 ||
                    mine == "Level3" && game.Inventory.GetTotalValue() + game.Money >= game.Debt) break;
                if (mine == "Level2" && ore.Mineral != gold) continue;
                int damage = game.MiningDamage;
                for (int layer = 2; layer > 0 && ore.IsBuried; layer--)
                {
                    Vector3 point = ore.transform.position + Vector3.up * layer;
                    var stone = chunks.FirstOrDefault(c => c.MatchesScan(point, Vector3.up, point));
                    if (stone == null) continue;
                    for (int hp = Health(stone); hp > 0; hp -= damage) { stone.Hit(damage, point, Vector3.up); swings++; }
                }
                if (ore.IsBuried) throw new Exception("Unbroken cover in " + mine);
                if (mine == "Level1" && count == 0)
                {
                    var anchor = ore.transform.position;
                    Check(game.GetComponent<GameHUD>().TryScan(game.CurrentLevel, anchor + Vector3.up * 2,
                        out var pointNow, out var depthNow, out _) && pointNow == anchor && depthNow == 0,
                        "Scanner stays on exposed rare ore until mined");
                }
                for (int hp = Health(ore); hp > 0; hp -= damage) { ore.Hit(damage, ore.transform.position); swings++; }
                count++;
                if (mine == "Tutorial" && count == 3 || mine == "Level2" && count == 5 || count % 6 == 0 || count == ores.Length)
                {
                    float until = Time.realtimeSinceStartup + 4;
                    while (game.TotalOreCollected < initial + count && Time.realtimeSinceStartup < until)
                    {
                        foreach (var drop in UnityEngine.Object.FindObjectsByType<OrePickup>())
                        {
                            if (drop.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
                            drop.transform.position = PlayerUtil.GetPlayer().position + Vector3.up;
                        }
                        yield return null;
                    }
                    if (game.TotalOreCollected != initial + count)
                        throw new Exception($"Pickup mismatch in {mine} {game.TotalOreCollected}/{initial+count}, drops={UnityEngine.Object.FindObjectsByType<OrePickup>().Length}, {game.State}, timescale={Time.timeScale}");
                }
            }
            Check(count > 0, $"Earned run {mine} collected {count}, cumulative swings {swings}");
            if (mine == "Tutorial")
                Check(game.CurrentLevel.GetObjectiveText().Contains("回大廳賣礦") &&
                    game.CurrentLevel.GetObjectiveText().Length <= 18, "Compact tutorial objective after third pickup");
            if (mine == "Level2" && game.State == GameState.Paused)
            {
                UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
                while (!Ready("Level3")) yield return null;
            }
            Portal("Lobby").Interact();
            while (!Ready("Lobby")) yield return null;
            if (mine == "Level2")
            {
                while (game.State != GameState.Paused && !game.HasCompletedLevel(3)) yield return null;
                yield return null;
                if (game.State == GameState.Paused)
                    UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
                Check(game.DeliveredCount(3) == 5, "Five mined gold delivered");
                continue;
            }
            Machine Station(Machine.MachineType kind) => UnityEngine.Object.FindObjectsByType<Machine>().Single(m => new SerializedObject(m).FindProperty("type").enumValueIndex == (int)kind);
            Station(Machine.MachineType.SellOre).Interact();
            ShopUI.Instance.Sell();
            if (mine == "Tutorial") Check(game.BuySupply(Supply.Scanner, out _), "First sale funds scanner");
            if (mine == "Level1") Check(game.BuySupply(Supply.Oxygen, out _), "Mined income funds oxygen");
            ShopUI.Instance.Close();
            if (mine == "Level1") Check(game.TryUpgradeEquipment() && game.TryUpgradeEquipment(), "Mined income funds Lv.3");
            if (mine == "Level3")
            {
                Station(Machine.MachineType.RepayDebt).Interact();
                ShopUI.Instance.ConfirmPayment();
                yield return null;
                Check(game.State == GameState.Victory && game.Debt == 0 &&
                      game.Money == game.SalesRevenue + game.BonusMoney - 1_076_000,
                      $"Earned victory: revenue={game.SalesRevenue} bonuses={game.BonusMoney} cash={game.Money}");
                break;
            }
            while (game.State != GameState.Paused) yield return null;
            UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
        }
    }
}
