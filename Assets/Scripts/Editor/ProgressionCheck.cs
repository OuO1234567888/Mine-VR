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
        var settings = UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget
            .XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        var xr = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        Check(settings != null && !settings.InitManagerOnStart &&
              settings.Manager.activeLoaders.OfType<UnityEngine.XR.OpenXR.OpenXRLoader>().Any() &&
              xr.GetFeature<UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile>().enabled &&
              xr.GetFeature<UnityEngine.XR.OpenXR.Features.Interactions.ValveIndexControllerProfile>().enabled,
              "Desktop OpenXR loader and Touch/Index profiles");
        var issues = new System.Collections.Generic.List<UnityEngine.XR.OpenXR.Features.OpenXRFeature.ValidationRule>();
        UnityEditor.XR.OpenXR.OpenXRProjectValidation.GetCurrentValidationIssues(issues, BuildTargetGroup.Standalone);
        foreach (var issue in issues)
            Debug.Log("[XR validation] " + (issue.error ? "Error: " : "Note: ") + issue.message);
        Check(!issues.Any(issue => issue.error || issue.errorEnteringPlaymode), "OpenXR Standalone project validation");
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
    }

    [InitializeOnEnterPlayMode]
    static void Begin(EnterPlayModeOptions options)
    {
        if (!SessionState.GetBool(Key, false)) return;
        SessionState.EraseBool(Key);
        deadline = EditorApplication.timeSinceStartup + 120;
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

    static void CheckRig(GameManager game)
    {
        var root = new GameObject("VR test origin", typeof(CharacterController));
        root.transform.position = Vector3.up * 500;
        var camera = new GameObject("Test eyes").transform;
        camera.SetParent(root.transform, false);
        var rig = new MineRig(root.transform, camera, root.GetComponent<CharacterController>());
        var ore = new GameObject("Strike test", typeof(BoxCollider), typeof(Minable));
        try
        {
            var head = new Pose(Vector3.up * 1.7f, Quaternion.Euler(0, 20, 0));
            var hand = new MineXR.Hand { tracked = true, grip = true,
                pose = new Pose(new Vector3(.35f, 1, .45f), Quaternion.identity) };
            rig.Track(head, true, default, hand, true);
            Check(rig.Holding && Mathf.Approximately(camera.localPosition.y, 1.7f) &&
                  Quaternion.Angle(head.rotation, camera.localRotation) < .1f, "Tracked head and right grip");
            ore.transform.localScale = Vector3.one * .12f;
            ore.transform.position = rig.Tip + Vector3.forward * .24f;
            Physics.SyncTransforms();
            Check(rig.Swing(.02f, game, false) == null, "No strike on grip");
            hand.pose.position.z += .02f;
            rig.Track(head, true, default, hand, true);
            Check(rig.Swing(.04f, game, false) == null, "Slow motion rejected");
            hand.pose.position.z += .28f;
            rig.Track(head, true, default, hand, true);
            var block = ore.GetComponent<Minable>();
            Check(rig.Swing(.04f, game, false) == block && Mathf.Approximately(block.MiningProgress, .2f),
                "Fast swept strike damages real ore once");
            Check(rig.Swing(.02f, game, false) == null && Mathf.Approximately(block.MiningProgress, .2f),
                "Stationary tool cannot hit twice");
            rig.Track(head, true, hand, default, true);
            Check(rig.Holding && rig.Swing(.02f, game, false) == null, "Switch to left hand without phantom strike");
            rig.Turn(1);
            rig.Turn(1);
            Check(Mathf.Abs(root.transform.eulerAngles.y - 30) < .1f, "Snap turn requires stick reset");
            hand.grip = false;
            rig.Track(head, true, hand, default, true);
            Check(!rig.Holding, "Grip release");
            hand.grip = true;
            rig.Track(head, true, hand, default, true);
            rig.Track(head, true, default, default, true);
            Check(!rig.Holding, "Tracking loss releases tool");
            rig.Track(head, true, hand, default, false);
            Check(!rig.Holding, "Paused mining blocked");
        }
        finally
        {
            rig.Dispose();
            UnityEngine.Object.Destroy(ore);
            UnityEngine.Object.Destroy(root);
        }
    }

    static IEnumerator Play()
    {
        while (!Ready("MainMenu")) yield return null;
        UnityEngine.Object.FindAnyObjectByType<MainMenuUI>().StartGame();
        while (!Ready("Tutorial")) yield return null;
        var game = GameManager.Instance;
        var gold = AssetDatabase.LoadAssetAtPath<OreData>("Assets/DataAsset/gold.asset");
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        PlaySettings.Apply(-10, 10, 290, false);
        Check(PlaySettings.Volume == 0 && PlaySettings.Mouse == 25 && PlaySettings.Stick == 250 &&
              !PlaySettings.Guide && AudioListener.volume == 0f, "Settings bounds and mute");
        PlaySettings.Defaults();
        Check(PlaySettings.Volume == 100 && PlaySettings.Mouse == 100 && PlaySettings.Stick == 100 &&
              PlaySettings.Guide && AudioListener.volume == 1f, "Settings defaults");
        Check(GameHUD.Bearing(0) == "正前方" && GameHUD.Bearing(179) == "正後方" &&
              GameHUD.Bearing(90).StartsWith("右") && GameHUD.Bearing(-90).StartsWith("左"), "Exit directions");
        var sample = new GameObject("Mining progress check", typeof(BoxCollider), typeof(Minable));
        var block = sample.GetComponent<Minable>();
        block.Hit(2, Vector3.zero);
        Check(Mathf.Approximately(block.MiningProgress, .4f), "Mining progress after hit");
        UnityEngine.Object.Destroy(sample);
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Start));
            yield return null;
            Check(game.State == GameState.Paused, "Gamepad pauses");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadLeft));
            yield return null;
            Check(PlaySettings.Volume == 95, "Gamepad opens settings and adjusts volume");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return null;
            Check(game.State == GameState.Paused && Ready("Tutorial"), "Settings returns to pause");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            yield return null;
            Check(game.State == GameState.Playing, "Gamepad resumes");
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            PlaySettings.Defaults();
        }
        Check(!MineXR.Running, "Desktop input stays active without VR");
        CheckRig(game);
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
        game.CollectOre(gold, 3);
        game.Pause();
        player.ReturnToSpawn();
        game.Resume();
        Check(game.Inventory.Count(gold) == 3, "Rescue keeps inventory");
        Check(Portal("Lobby").IsLobbyExit, "Tutorial exit guidance");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(Portal("Level1").Prompt.Contains("尚未解鎖"), "Level1 locked before sale");
        Check(game.SellAllOre() == gold.SellPrice * 3, "Guide price matches sale");
        yield return null;
        Check(game.TutorialCompleted && game.State == GameState.Paused, "Tutorial results");
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().ContinueGame();
        Check(Portal("@last").Prompt.Contains("已封閉"), "Tutorial return sealed");
        Portal("Level1").Interact();
        while (!Ready("Level1")) yield return null;
        Check(Portal("Lobby").IsLobbyExit, "Level1 exit guidance");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        game.AddMoney(2000);
        Check(game.TryUpgradeEquipment(), "Buy Lv.2");
        yield return null;
        Check(Portal("Level2").Prompt.Contains("尚未解鎖"), "Lv.2 insufficient");
        game.Pause();
        Check(game.TryUpgradeEquipment(), "Buy Lv.3");
        game.Resume();
        yield return null;
        Check(game.MiningDamage == 2 && Mathf.Approximately(game.MiningSpeed, 1.3f), "Upgrade applies mining stats");
        Check(game.HasCompletedLevel(2) && game.State == GameState.Playing, "Lobby upgrade");
        Portal("Level2").Interact();
        while (!Ready("Level2")) yield return null;
        Check(Portal("Lobby").IsLobbyExit, "Level2 exit guidance");
        game.CollectOre(gold, 2);
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(game.DeliveredCount(3) == 2 && Portal("Level3").Prompt.Contains("尚未解鎖"), "Partial delivery");
        Portal("@last").Interact();
        while (!Ready("Level2")) yield return null;
        game.CollectOre(gold, 4);
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Check(game.HasCompletedLevel(3) && game.Inventory.Count(gold) == 1, "Delivery keeps surplus");
        Portal("Level3").Interact();
        while (!Ready("Level3")) yield return null;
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
        float before = gas.SecondsRemaining;
        UnityEngine.Object.FindAnyObjectByType<GasSource>().Seal();
        Check(gas.SecondsRemaining > before && before > 0, "Valve extends gas countdown");
        Portal("Lobby").Interact();
        while (!Ready("Lobby")) yield return null;
        Portal("@last").Interact();
        while (!Ready("Level3")) yield return null;
        Check(GasSource.ActiveCount == 2, "Valve remains sealed after lobby visit");
        game.CollectOre(gold, 7);
        int savedMoney = game.Money;
        Check(game.SaveRun() && GameManager.HasSave, "Write save");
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
        Check(game.Money == savedMoney && game.Inventory.Count(gold) == 7 && game.DeliveredCount(3) == 5 &&
              game.EquipmentLevel == 3 && game.HasCompletedLevel(3) && GasSource.ActiveCount == 2,
              "Menu restores inventory, progress and valves");
        foreach (var source in UnityEngine.Object.FindObjectsByType<GasSource>())
            source.Seal();
        Check(GasSource.ActiveCount == 0, "Valves sealed");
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
        game.AddMoney(game.Debt);
        game.RepayDebt(0);
        yield return null;
        Check(!GameManager.HasSave, "Finished game no longer offered");
        Check(game.State == GameState.Victory && game.HasCompletedLevel(4) && TutorialCompleteUI.ConsumesInput, "Victory");
        UnityEngine.Object.FindAnyObjectByType<TutorialCompleteUI>().RetryTutorial();
        while (!Ready("Tutorial")) yield return null;
        Check(game.HighestLevelReached == 1 && game.DeliveredCount(3) == 0 && game.Debt > 0 &&
              !game.TutorialCompleted && game.EquipmentLevel == 1, "New run");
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
    }
}
