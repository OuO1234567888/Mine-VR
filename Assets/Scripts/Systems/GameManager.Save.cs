using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GameManager
{
    [Serializable]
    private class SaveData
    {
        public int version, money, debt, equipment, collected, sales, highest;
        public int pending, upgrade, delivery, goldDelivered, finalLevel;
        public string scene, lastMine;
        public bool moved, manualOpened, notice, victory;
        public int mineNotice;
        public int[] completed;
        public string[] valves;
        public List<OreStack> inventory;
        public Journal journal;
        public int originalDebt;
        public Minable.Visit visit;
        public Vector3 position;
        public float yaw, pitch, gas, spread;
    }

    [Serializable]
    private struct OreStack
    {
        public string ore;
        public int count;
    }

    // Batch tests must never open the player's save.
    private static readonly string TestId = Guid.NewGuid().ToString("N");
    private static string SavePath => PlayerBuildCheck.IsTest
        ? Path.Combine(Application.temporaryCachePath, "mine-test-" + TestId + ".json")
        : Path.Combine(Application.persistentDataPath, "mine-run.json");

    private SaveData pendingRestore;
    public Minable.Visit VisitFor(string scene) =>
        pendingRestore?.scene == scene && pendingRestore.visit != null
            ? pendingRestore.visit : new Minable.Visit { layout = 1, seed = UnityEngine.Random.Range(1, int.MaxValue) };

    private bool runActive;
    private float nextSave;
    private Scene savedScene;
    private string previousJson;
    private bool recoveredFromBackup;
    private static bool IsMine(string name) => name is "Tutorial" or "Level1" or "Level2" or "Level3";

    private void LateUpdate()
    {
        // Both PlayerController.Start and LevelController.Start must finish first.
        if (pendingRestore != null)
        {
            var data = pendingRestore;
            if (SceneManager.GetActiveScene().name != data.scene) return;
            var player = PlayerUtil.GetPlayer()?.GetComponent<PlayerController>();
            if (player == null || (IsMine(data.scene) && CurrentLevel == null)) return;
            pendingRestore = null;
            Physics.SyncTransforms();
            player.RestorePose(data.position, data.yaw, data.pitch);
            if (CurrentLevel != null && CurrentLevel.Gas != null)
            {
                CurrentLevel.Gas.ResetGas();
                CurrentLevel.Gas.AddGas(data.gas);
                CurrentLevel.Gas.RestoreSpread(data.spread);
            }
            savedScene = SceneManager.GetActiveScene();
            nextSave = Time.unscaledTime + 10f;
        }
        if (!runActive) return;
        // Checkpoint even on a quick round trip (including another visit to
        // the same mine). Wait until the destination has a live player.
        var scene = SceneManager.GetActiveScene();
        if (scene != savedScene)
        {
            if (scene.name == "MainMenu" || PlayerUtil.GetPlayer() == null ||
                (IsMine(scene.name) && (CurrentLevel == null || CurrentLevel.Visit == null))) return;
            savedScene = scene;
        }
        else if (Time.unscaledTime < nextSave || State != GameState.Playing) return;
        nextSave = Time.unscaledTime + 10f;
        SaveRun();
    }

    public string SaveStatus { get; private set; } = "";
    public int LastResumeFrame { get; private set; } = -1;

    public void PauseForInterruption()
    {
        if (!runActive || pendingRestore != null || State != GameState.Playing ||
            SceneManager.GetActiveScene().name == "MainMenu") return;
        Pause();
        SaveRun();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused || PlayerBuildCheck.IsTest) return;
        if (State == GameState.Playing) PauseForInterruption();
        else SaveRun();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) OnApplicationFocus(false);
    }

    public bool SaveRun()
    {
        bool saved = WriteSave();
        if (saved)
        {
            savedScene = SceneManager.GetActiveScene();
            nextSave = Time.unscaledTime + 10f;
        }
        SaveStatus = saved ? "已儲存　" + DateTime.Now.ToString("HH:mm:ss") :
            "尚未儲存，請確認磁碟空間並重試";
        return saved;
    }

    private bool WriteSave()
    {
        if (!runActive || pendingRestore != null || State == GameState.LevelComplete) return false;
        string scene = SceneManager.GetActiveScene().name;
        if (!IsMine(scene) && scene != "Lobby") return false;

        var player = PlayerUtil.GetPlayer()?.GetComponent<PlayerController>();
        if (player == null || (IsMine(scene) && (CurrentLevel == null || CurrentLevel.Visit == null))) return false;
        var data = new SaveData
        {
            version = 4, originalDebt = originalDebt,
            position = player.transform.position, yaw = player.transform.eulerAngles.y, pitch = player.Pitch,
            visit = CurrentLevel != null ? CurrentLevel.Visit : null,
            spread = CurrentLevel != null && CurrentLevel.Gas != null ? CurrentLevel.Gas.SpreadSeconds : 0f,
            gas = CurrentLevel != null && CurrentLevel.Gas != null ? CurrentLevel.Gas.Normalized : 0f,
            journal = journal, scene = scene, lastMine = LastMineScene, highest = HighestLevelReached,
            money = Money, debt = Debt, equipment = EquipmentLevel, collected = TotalOreCollected,
            sales = SellCount, moved = TutorialMoved, manualOpened = TutorialManualOpened, notice = TutorialNoticePending, mineNotice = MineNoticePending,
            pending = pendingLevel, upgrade = upgradeTarget, delivery = deliveryTarget,
            goldDelivered = DeliveredCount(3), finalLevel = finalDebtLevelIndex ?? 0,
            completed = new List<int>(completedLevels).ToArray(),
            valves = new List<string>(sealedValves).ToArray(),
            inventory = new List<OreStack>(), victory = State == GameState.Victory
        };
        foreach (var pair in Inventory.Items)
            data.inventory.Add(new OreStack { ore = pair.Key.name, count = pair.Value });

        string json = JsonUtility.ToJson(data);
        if (json == previousJson && File.Exists(SavePath)) return true;
        try
        {
            string path = SavePath;
            File.WriteAllText(path + ".tmp", json);
            // After recovering, keep the known-good backup until the repaired
            // primary has itself survived a successful save.
            if (File.Exists(path)) File.Replace(path + ".tmp", path, recoveredFromBackup ? null : path + ".bak");
            else File.Move(path + ".tmp", path);
            recoveredFromBackup = false;
            previousJson = json;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning("無法儲存進度：" + ex.Message);
            ShowMessage("存檔失敗，請檢查磁碟空間與權限");
            return false;
        }
    }

    private static bool ValidProgress(SaveData data)
    {
        static bool ValidTimer(float seconds) => float.IsFinite(seconds) && seconds >= 0;
        if (data.collected < 0 || data.sales < 0 || data.goldDelivered < 0 ||
            data.version >= 3 && (data.debt > data.originalDebt || !float.IsFinite(data.gas) ||
                !ValidTimer(data.spread) || !float.IsFinite(data.position.sqrMagnitude) ||
                !float.IsFinite(data.yaw) || !float.IsFinite(data.pitch))) return false;
        var j = data.journal;
        if (j != null && (!ValidTimer(j.seconds) || !ValidTimer(j.oxygen) || !ValidTimer(j.scanner) ||
            !ValidTimer(j.rush) || !ValidTimer(j.breeze) || j.spent < 0 || j.revenue < 0 || j.knockouts < 0))
            return false;
        long total = 0;
        foreach (var stack in data.inventory)
            if ((total += stack.count) > int.MaxValue) return false;
        var ids = new HashSet<string>();
        foreach (string id in data.valves)
            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) return false;
        return true;
    }

    private static SaveData ReadSave() => ReadSave(out _, out _);

    private static SaveData ReadSave(out Dictionary<string, OreData> ores, out bool backup)
    {
        backup = false;
        var catalog = Resources.Load<OreCatalog>("OreCatalog");
        var byName = ores = new Dictionary<string, OreData>();
        if (catalog == null || catalog.ores == null) return null;
        foreach (var ore in catalog.ores)
            if (ore != null) byName[ore.name] = ore;

        foreach (string path in new[] { SavePath, SavePath + ".bak" })
        {
            if (!File.Exists(path)) continue;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null || (data.version < 1 || data.version > 4) ||
                    (data.version >= 2 && data.journal == null) || data.completed == null ||
                    data.inventory == null || data.valves == null || !IsMine(data.lastMine) ||
                    (!IsMine(data.scene) && data.scene != "Lobby") || data.money < 0 ||
                    (data.version >= 3 && (data.originalDebt <= 0 || data.gas < 0 || data.gas > 1 ||
                     (IsMine(data.scene) && (data.visit?.stones == null || data.visit.ores == null ||
                        data.visit.stones.Contains(null) || data.visit.ores.Contains(null))))) ||
                    data.debt < 0 || data.equipment < 1 || data.highest < 1 || data.highest > 4 ||
                    data.equipment > Instance.MaxEquipmentLevel || !Application.CanStreamedLevelBeLoaded(data.scene) ||
                    !ValidProgress(data) || data.inventory.Exists(x => x.count <= 0 ||
                        string.IsNullOrEmpty(x.ore) || !byName.ContainsKey(x.ore)))
                    continue;
                if (data.version < 4) ConvertLegacyEconomy(data);
                backup = path != SavePath;
                return data;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogWarning("存檔讀取失敗：" + ex.Message);
            }
        }
        return null;
    }

    // Convert existing purchasing power once, before either preview or restore.
    // Preserve the source version until saving so pre-v3 slots still skip pose restoration.
    private static int ConvertLegacyMoney(long value) =>
        (int)Math.Min(int.MaxValue, (Math.Max(0L, value) * 500L + 1L) / 3L);

    private static void ConvertLegacyEconomy(SaveData data)
    {
        int principal = data.version < 3 ? 4500 : data.originalDebt;
        int remaining = data.version == 1 ? Mathf.Clamp(data.debt - 5500, 0, principal) : data.debt;
        data.originalDebt = ConvertLegacyMoney(principal);
        data.debt = ConvertLegacyMoney(remaining);
        data.money = ConvertLegacyMoney(data.money);
        if (data.journal != null)
        {
            data.journal.revenue = ConvertLegacyMoney(data.journal.revenue);
            data.journal.spent = ConvertLegacyMoney(data.journal.spent);
            data.journal.bonusPaid = ConvertLegacyMoney((long)data.journal.bonuses * 80);
        }
    }

    private static string SavedObjective(SaveData data)
    {
        bool Done(int index) => Array.IndexOf(data.completed, index) >= 0;
        if (!Done(1))
        {
            if (!data.manualOpened) return "開啟礦工手冊（F1 / LB）";
            if (data.collected < TutorialOreRequired) return $"教學採礦 {data.collected}/{TutorialOreRequired}";
            if (data.sales == 0) return "到交易大廳的賣礦機出售礦物";
        }
        if (!Done(2)) return $"小礦坑　將裝備升至 Lv.{(data.upgrade > 0 ? data.upgrade : 3)}";
        if (!Done(3)) return $"中礦坑　已繳交金礦 {data.goldDelivered}/{(data.delivery > 0 ? data.delivery : 5)}";
        if (data.valves.Length < RequiredValves) return $"大礦坑　已關閉閥門 {data.valves.Length}/{RequiredValves}";
        return data.debt > 0 ? "到交易大廳的還款機還清欠款" : "返回大礦坑完成任務";
    }

    public static string SavePreview()
    {
        var data = ReadSave();
        if (data == null || data.victory) return "";
        string location = data.scene switch
        {
            "Level1" => "小礦坑", "Level2" => "中礦坑", "Level3" => "大礦坑",
            "Lobby" => "交易大廳", _ => "教學礦坑"
        };
        return $"{location}　裝備 Lv.{data.equipment}　持有 ${data.money:N0}　欠款 ${data.debt:N0}\n任務　{SavedObjective(data)}";
    }

    public static bool HasSave => ReadSave() is { victory: false };

    public bool TryContinue(out string scene)
    {
        scene = null;
        var data = ReadSave(out var ores, out bool backup);
        if (data == null || data.victory) return false;

        ResetRun();
        recoveredFromBackup = backup;
        if (backup) announcements.Enqueue("主存檔無法讀取，已恢復上一份備份");
        Money = data.money;
        originalDebt = data.originalDebt;
        Debt = data.debt;
        pendingRestore = data.version >= 3 ? data : null;
        EquipmentLevel = data.equipment;
        TotalOreCollected = data.collected;
        SellCount = data.sales;
        HighestLevelReached = data.highest;
        LastMineScene = data.lastMine;
        TutorialMoved = data.moved;
        completedLevels.UnionWith(data.completed);
        TutorialCompleted = HasCompletedLevel(1);
        TutorialManualOpened = data.manualOpened || TutorialCompleted;
        TutorialNoticePending = data.notice;
        MineNoticePending = (data.mineNotice == 2 || data.mineNotice == 3) &&
            HasCompletedLevel(data.mineNotice) ? data.mineNotice : 0;
        sealedValves.UnionWith(data.valves);
        pendingLevel = data.pending;
        upgradeTarget = data.upgrade;
        deliveryTarget = data.delivery;
        deliveredOre[3] = data.goldDelivered;
        if (data.finalLevel > 0) finalDebtLevelIndex = data.finalLevel;
        foreach (var stack in data.inventory) Inventory.Add(ores[stack.ore], stack.count);
        RestoreJournal(data.version == 1 ? null : data.journal);
        scene = data.scene;
        runActive = true;
        RaiseStatsChanged();
        return true;
    }
}
