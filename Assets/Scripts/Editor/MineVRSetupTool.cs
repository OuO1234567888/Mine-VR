using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一鍵設定「關卡邏輯與系統機制」：建立礦石資料與掉落物、在 MainScene 放好機台／安全區／關卡控制器，
/// 並把掉落物指定給場景裡的可挖石塊。
///
/// 使用方式：開啟 MainScene → 上方選單 MineVR → 一鍵全部設定 → 存檔（Ctrl+S）。
/// 所有東西都放在名為「MineVR 系統」的物件底下，位置只是預設值，之後可以直接拖曳調整。
/// 想重做的話，把「MineVR 系統」刪掉再執行一次即可。
/// </summary>
public static class MineVRSetupTool
{
    private const string OreFolder = "Assets/Data/Ores";
    private const string DropFolder = "Assets/Prefabs/Drops";
    private const string MaterialFolder = "Assets/Materials/MineVR";
    private const string RootName = "MineVR 系統";
    private const string HallSceneName = "Lobby";

    private class OreInfo
    {
        public string key;          // 檔名用
        public string displayName;  // 遊戲內顯示
        public int price;
        public string cubePath;     // 掉落物外觀（隊友做好的方塊 Prefab）
        public Color fallbackColor;
    }

    private static readonly OreInfo[] Ores =
    {
        new OreInfo { key = "Coal",    displayName = "煤炭",   price = 10,  cubePath = "Assets/3D Models/Cube/Coal Ore Cube.prefab",         fallbackColor = new Color(0.15f, 0.15f, 0.15f) },
        new OreInfo { key = "Copper",  displayName = "銅礦",   price = 25,  cubePath = "Assets/3D Models/Cube/Copper Ore Cube.prefab",       fallbackColor = new Color(0.85f, 0.45f, 0.25f) },
        new OreInfo { key = "Iron",    displayName = "鐵礦",   price = 45,  cubePath = "Assets/3D Models/Cube/Iron Ore Cube.prefab",         fallbackColor = new Color(0.75f, 0.7f, 0.65f) },
        new OreInfo { key = "Lapis",   displayName = "青金石", price = 70,  cubePath = "Assets/3D Models/Cube/Lapis Lazuli Ore Cube.prefab", fallbackColor = new Color(0.2f, 0.3f, 0.85f) },
        new OreInfo { key = "Redstone",displayName = "紅石",   price = 70,  cubePath = "Assets/3D Models/Cube/Redstone Ore Cube.prefab",     fallbackColor = new Color(0.85f, 0.1f, 0.1f) },
        new OreInfo { key = "Gold",    displayName = "金礦",   price = 110, cubePath = "Assets/3D Models/Cube/Gold Ore Cube.prefab",         fallbackColor = new Color(0.95f, 0.8f, 0.2f) },
        new OreInfo { key = "Emerald", displayName = "綠寶石", price = 180, cubePath = "Assets/3D Models/Cube/Emerald Ore Cube.prefab",      fallbackColor = new Color(0.1f, 0.8f, 0.4f) },
        new OreInfo { key = "Diamond", displayName = "鑽石",   price = 300, cubePath = "Assets/3D Models/Cube/Diamond Ore Cube.prefab",      fallbackColor = new Color(0.4f, 0.9f, 0.95f) },
    };

    // 各區會掉哪些礦（越深越值錢）。順序：教學區、第 2 關、第 3 關、第 4 關
    private static readonly string[][] OreTables =
    {
        new[] { "Coal", "Coal", "Copper" },
        new[] { "Coal", "Copper", "Copper", "Iron" },
        new[] { "Iron", "Iron", "Lapis", "Redstone", "Gold" },
        new[] { "Gold", "Gold", "Emerald", "Diamond" },
    };

    // 場景裡各區的物件名稱（隊友已經建好）
    private static readonly string[] AreaObjectNames = { "LevelTutorial", "Level1", "Level2", "Level3" };
    private static readonly string[] RoadObjectNames = { "RoadToLevelTutorial", "RoadToLevel1", "RoadToLevel2", "RoadToLevel3" };

    // 目前專案是一個關卡一個場景：第 1 關教學、第 2～4 關依序是 Level1、Level2、Level3
    private static readonly string[] SceneNames = { "Tutorial", "Level1", "Level2", "Level3" };
    private static readonly string[] LevelTitles = { "教學", "小礦坑", "中礦坑", "大礦坑" };

    private static string ScenePath(string sceneName)
    {
        return "Assets/Scenes/" + sceneName + ".unity";
    }

    // ------------------------------------------------------------------ 選單

    [MenuItem("MineVR/一鍵設定全部關卡場景")]
    public static void SetupAllScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("MineVR", "請先停止 Play 模式再執行。", "好");
            return;
        }

        bool go = EditorUtility.DisplayDialog("MineVR",
            "會依序打開 Tutorial、Level1、Level2、Level3 四個場景，在每個場景建立機台、安全區、關卡控制器、" +
            "指定掉落物並自動存檔，最後把關卡場景加進 Build Settings。\n\n" +
            "已經設定過的場景（已有「" + RootName + "」）會跳過。\n要繼續嗎？",
            "開始", "取消");
        if (!go || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Dictionary<string, OreData> ores = CreateOreAssets();
        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);

        string done = "";
        string skipped = "";
        string missing = "";
        int totalDrops = 0;

        for (int i = 0; i < SceneNames.Length; i++)
        {
            string path = ScenePath(SceneNames[i]);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                missing += SceneNames[i] + " ";
                continue;
            }

            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (GameObject.Find(RootName) != null)
            {
                skipped += SceneNames[i] + " ";
                continue;
            }

            BuildLevelScene(i, ores);
            totalDrops += AssignDrops(drops, i);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            done += SceneNames[i] + " ";
        }

        // 交易大廳（隊友做的 Lobby 場景）：放機台與三個礦坑傳送點
        string lobbyPath = ScenePath(HallSceneName);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(lobbyPath) != null)
        {
            EditorSceneManager.OpenScene(lobbyPath, OpenSceneMode.Single);
            if (GameObject.Find(RootName) != null)
            {
                skipped += HallSceneName + " ";
            }
            else
            {
                BuildLobbyScene(ores);
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                done += HallSceneName + " ";
            }
        }

        AddScenesToBuildSettings();

        EditorUtility.DisplayDialog("MineVR",
            "完成！\n\n已設定：" + (done.Length > 0 ? done : "（無）") +
            "\n已跳過（之前設定過）：" + (skipped.Length > 0 ? skipped : "（無）") +
            (missing.Length > 0 ? "\n找不到場景：" + missing : "") +
            "\n指定掉落物的石塊：" + totalDrops + " 個" +
            "\n\n機台、安全區、入口的位置只是預設值，請開各場景調整到適合的地方，再按 Ctrl+S 存檔。\n" +
            "測試請從 MainMenu 場景按 Play，再點開始遊戲。",
            "好");
    }

    [MenuItem("MineVR/設定目前開啟的場景")]
    public static void SetupCurrentScene()
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        int levelIndex = System.Array.IndexOf(SceneNames, scene.name);
        bool isLobby = scene.name == HallSceneName;
        bool multiArea = levelIndex < 0 && !isLobby && GameObject.Find(AreaObjectNames[1]) != null && GameObject.Find(AreaObjectNames[2]) != null;

        if (levelIndex < 0 && !multiArea && !isLobby)
        {
            EditorUtility.DisplayDialog("MineVR",
                "不認得場景「" + scene.name + "」。\n請打開 Tutorial、Level1、Level2、Level3 或 Lobby 其中一個再執行。", "好");
            return;
        }

        if (!ConfirmRedo())
            return;

        Dictionary<string, OreData> ores = CreateOreAssets();

        if (isLobby)
        {
            BuildLobbyScene(ores);
            EditorUtility.DisplayDialog("MineVR", "大廳設定完成：4 台機台和 3 個礦坑傳送點。請按 Ctrl+S 存檔。", "好");
            return;
        }

        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);

        int assigned;
        if (levelIndex >= 0)
        {
            BuildLevelScene(levelIndex, ores);
            assigned = AssignDrops(drops, levelIndex);
        }
        else
        {
            BuildSceneObjects(ores);
            assigned = AssignDrops(drops, -1);
        }

        EditorUtility.DisplayDialog("MineVR",
            "場景設定完成（指定了 " + assigned + " 個石塊的掉落物）。請按 Ctrl+S 存檔。", "好");
    }

    [MenuItem("MineVR/建立暫用交易大廳場景（Lobby）")]
    public static void CreatePlaceholderHall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("MineVR", "請先停止 Play 模式再執行。", "好");
            return;
        }

        string hallPath = ScenePath(HallSceneName);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(hallPath) != null)
        {
            EditorUtility.DisplayDialog("MineVR",
                "已經有 " + hallPath + "，不會覆蓋。\n要在大廳放機台和傳送點，請打開 Lobby 場景，選 MineVR → 設定目前開啟的場景。", "好");
            return;
        }

        string tutorialPath = ScenePath(SceneNames[0]);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(tutorialPath) == null ||
            !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Dictionary<string, OreData> ores = CreateOreAssets();

        // 玩家直接複製教學關那一個（含攝影機與控制器）
        UnityEngine.SceneManagement.Scene tutorial = EditorSceneManager.OpenScene(tutorialPath, OpenSceneMode.Single);
        PlayerController source = Object.FindFirstObjectByType<PlayerController>();
        if (source == null)
        {
            EditorUtility.DisplayDialog("MineVR", "教學關場景裡找不到玩家（PlayerController），無法建立大廳。", "好");
            return;
        }

        GameObject playerCopy = Object.Instantiate(source.gameObject);
        playerCopy.name = source.gameObject.name;

        UnityEngine.SceneManagement.Scene hall = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (GameObject root in hall.GetRootGameObjects())
        {
            if (root.GetComponent<Camera>() != null)
                Object.DestroyImmediate(root);
        }

        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(playerCopy, hall);
        playerCopy.transform.position = new Vector3(0f, 0.1f, -8f);
        playerCopy.transform.rotation = Quaternion.identity;

        // 暫時用一個平面當地板（Plane 預設 10x10，放大成 60x40）
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "地板（暫用平面）";
        floor.transform.position = Vector3.zero;
        floor.transform.localScale = new Vector3(6f, 1f, 4f);

        GameObject root2 = new GameObject(RootName);
        GameObject machines = NewChild(root2.transform, "機台", Vector3.zero);
        CreateMachine(machines.transform, "販賣機（賣礦）", new Vector3(-12f, 0f, 4f),
            Machine.MachineType.SellOre, new Color(0.2f, 0.75f, 0.35f));
        CreateMachine(machines.transform, "升級機（花錢升級）", new Vector3(-6f, 0f, 4f),
            Machine.MachineType.UpgradeEquipment, new Color(0.25f, 0.5f, 0.9f));
        GameObject craft = CreateMachine(machines.transform, "裝備製造機（礦物合成）", new Vector3(0f, 0f, 4f),
            Machine.MachineType.CraftEquipment, new Color(0.95f, 0.55f, 0.15f));
        SetupCraftRecipes(craft.GetComponent<Machine>(), ores);
        CreateMachine(machines.transform, "還款機", new Vector3(6f, 0f, 4f),
            Machine.MachineType.RepayDebt, new Color(0.85f, 0.2f, 0.2f));

        // 三個礦坑傳送點（教學關不放）。關卡編號：Level1 = 第 2 關，所以要先玩到第 2 關才解鎖
        GameObject portals = NewChild(root2.transform, "傳送點", Vector3.zero);
        for (int i = 1; i < SceneNames.Length; i++)
            CreateTeleport(portals.transform, "傳送點（" + LevelTitles[i] + "）", new Vector3(-8f + (i - 1) * 8f, 0f, 14f),
                SceneNames[i], LevelTitles[i], i + 1, new Color(0.6f, 0.3f, 0.9f));

        CreateSafeZone(NewChild(root2.transform, "安全區", Vector3.zero).transform, "安全區（大廳）",
            new Vector3(0f, 0f, 6f), new Vector3(60f, 8f, 40f));

        EditorSceneManager.SaveScene(hall, hallPath);
        AddScenesToBuildSettings();

        EditorUtility.DisplayDialog("MineVR",
            "已建立暫用大廳 " + hallPath + "，裡面有 4 台機台和 3 個礦坑傳送點，並加進 Build Settings。\n" +
            "版面只是佔位用，之後決定好大廳要怎麼做再改。",
            "好");
    }

    [MenuItem("MineVR/把關卡場景加入 Build Settings")]
    public static void AddScenesMenu()
    {
        int added = AddScenesToBuildSettings();
        EditorUtility.DisplayDialog("MineVR",
            added > 0 ? "已加入 " + added + " 個場景到 Build Settings。" : "Build Settings 已經包含所有關卡場景。", "好");
    }

    [MenuItem("MineVR/只建立礦石資料與掉落物")]
    public static void CreateAssetsOnly()
    {
        Dictionary<string, OreData> ores = CreateOreAssets();
        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);
        EditorUtility.DisplayDialog("MineVR", "已建立 " + ores.Count + " 種礦石資料與 " + drops.Count + " 個掉落物 Prefab。", "好");
    }

    [MenuItem("MineVR/只把掉落物指定給目前場景的石塊")]
    public static void AssignDropsOnly()
    {
        int levelIndex = System.Array.IndexOf(SceneNames, EditorSceneManager.GetActiveScene().name);
        Dictionary<string, OreData> ores = CreateOreAssets();
        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);
        int assigned = AssignDrops(drops, levelIndex);
        EditorUtility.DisplayDialog("MineVR", "已指定 " + assigned + " 個石塊的掉落物，請按 Ctrl+S 存檔。", "好");
    }

    private static bool ConfirmRedo()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing == null)
            return true;

        bool redo = EditorUtility.DisplayDialog("MineVR",
            "這個場景已經有「" + RootName + "」，代表之前設定過了。\n要刪掉重做嗎？（你手動調整的位置會被重設）",
            "刪掉重做", "取消");
        if (!redo)
            return false;

        Undo.DestroyObjectImmediate(existing);
        return true;
    }

    /// <summary>把 Tutorial、Level1~3 加進 Build Settings（沒有的才加），回傳新增數量。</summary>
    private static int AddScenesToBuildSettings()
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int added = 0;

        List<string> buildNames = new List<string>(SceneNames);
        buildNames.Add(HallSceneName);
        for (int i = 0; i < buildNames.Count; i++)
        {
            string path = ScenePath(buildNames[i]);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                continue;

            bool found = false;
            for (int j = 0; j < list.Count; j++)
            {
                if (list[j].path != path)
                    continue;

                found = true;
                if (!list[j].enabled)
                {
                    list[j].enabled = true;
                    added++;
                }
                break;
            }

            if (!found)
            {
                list.Add(new EditorBuildSettingsScene(path, true));
                added++;
            }
        }

        if (added > 0)
            EditorBuildSettings.scenes = list.ToArray();

        return added;
    }

    // ------------------------------------------------------------------ 礦石資料與掉落物

    private static OreData FindTeamOre(string key)
    {
        string fileName = key == "Lapis" ? "lapis lazuli" : key == "Diamond" ? "daimond" : key.ToLowerInvariant();
        OreData found = AssetDatabase.LoadAssetAtPath<OreData>("Assets/DataAsset/" + fileName + ".asset");
        if (found == null && key == "Diamond")
            found = AssetDatabase.LoadAssetAtPath<OreData>("Assets/DataAsset/diamond.asset");
        return found;
    }

    private static Dictionary<string, OreData> CreateOreAssets()
    {
        EnsureFolder(OreFolder);
        Dictionary<string, OreData> result = new Dictionary<string, OreData>();

        foreach (OreInfo info in Ores)
        {
            // 隊友的掉落物 Prefab 已經指向 Assets/DataAsset 裡的礦石資料，優先用那一份，避免同一種礦出現兩個資料
            // （背包是以資料檔為單位計算，兩份不同的檔案會被當成兩種礦）。價格是隊友設定的，這裡不去改。
            OreData teamOre = FindTeamOre(info.key);
            if (teamOre != null)
            {
                result[info.key] = teamOre;
                continue;
            }

            string path = OreFolder + "/" + info.key + ".asset";
            OreData ore = AssetDatabase.LoadAssetAtPath<OreData>(path);
            if (ore == null)
            {
                ore = ScriptableObject.CreateInstance<OreData>();
                AssetDatabase.CreateAsset(ore, path);

                SerializedObject so = new SerializedObject(ore);
                so.FindProperty("displayName").stringValue = info.displayName;
                so.FindProperty("sellPrice").intValue = info.price;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ore);
            }

            result[info.key] = ore;
        }

        AssetDatabase.SaveAssets();
        return result;
    }

    private static Dictionary<string, GameObject> CreateDropPrefabs(Dictionary<string, OreData> ores)
    {
        EnsureFolder(DropFolder);
        Dictionary<string, GameObject> result = new Dictionary<string, GameObject>();

        foreach (OreInfo info in Ores)
        {
            string path = DropFolder + "/" + info.key + " Drop.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                result[info.key] = existing;
                continue;
            }

            // 隊友做的掉落物（Assets/Prefab/DropOre）：已經有 OrePickup 就直接用，不再另外做一份
            string teamDropPath = "Assets/Prefab/DropOre/" + info.key.Replace("Lapis", "Lapis Lazuli") + " Ore Drop.prefab";
            GameObject teamDrop = AssetDatabase.LoadAssetAtPath<GameObject>(teamDropPath);
            if (teamDrop != null && teamDrop.GetComponentInChildren<OrePickup>(true) != null)
            {
                result[info.key] = teamDrop;
                continue;
            }

            GameObject root = new GameObject(info.key + " Drop");

            // 外觀：優先用隊友做好的礦石方塊，找不到就用有顏色的小方塊
            GameObject visual = null;
            // 隊友的掉落物沒有撿取功能時，只借它的外觀，再加上碰撞、物理和 OrePickup
            GameObject source = teamDrop != null ? teamDrop : AssetDatabase.LoadAssetAtPath<GameObject>(info.cubePath);
            if (source != null)
            {
                visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
                visual.transform.SetParent(root.transform, false);
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.transform.SetParent(root.transform, false);
                Renderer renderer = visual.GetComponent<Renderer>();
                if (renderer != null)
                    renderer.sharedMaterial = GetColorMaterial("Drop_" + info.key, info.fallbackColor);
            }

            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            if (teamDrop == null)
                visual.transform.localScale = Vector3.one * 0.3f;

            // 外觀上的 Collider 停用（隊友的 Prefab 不能直接刪元件），改用根物件上一個小球形碰撞體，避免卡住玩家
            Collider[] visualColliders = visual.GetComponentsInChildren<Collider>();
            for (int i = 0; i < visualColliders.Length; i++)
                visualColliders[i].enabled = false;

            SphereCollider sphere = root.AddComponent<SphereCollider>();
            sphere.radius = 0.2f;

            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 0.2f;

            OrePickup pickup = root.AddComponent<OrePickup>();
            SerializedObject so = new SerializedObject(pickup);
            so.FindProperty("ore").objectReferenceValue = ores[info.key];
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            result[info.key] = saved;
        }

        AssetDatabase.SaveAssets();
        return result;
    }

    // ------------------------------------------------------------------ 場景物件

    private static void BuildSceneObjects(Dictionary<string, OreData> ores)
    {
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "MineVR 設定");

        // 起點：玩家一開始站的位置（找不到就用原點）
        PlayerController playerController = Object.FindFirstObjectByType<PlayerController>();
        Vector3 start = playerController != null ? playerController.transform.position : Vector3.zero;
        Vector3 groundStart = start;

        // 各關入口：優先用隊友做的「RoadToLevelX」道路中心，找不到就用 LevelX 物件位置
        Vector3[] entries = new Vector3[4];
        entries[0] = groundStart;
        for (int i = 1; i < 4; i++)
            entries[i] = FindEntry(RoadObjectNames[i], AreaObjectNames[i], groundStart);

        // ---- 機台區（起點前方一排）----
        GameObject machines = NewChild(root.transform, "機台", Vector3.zero);
        Vector3 machineBase = start + new Vector3(0f, 0f, 7f);
        GameObject sell = CreateMachine(machines.transform, "販賣機（賣礦）", machineBase + new Vector3(-6f, 0f, 0f),
            Machine.MachineType.SellOre, new Color(0.2f, 0.75f, 0.35f));
        GameObject upgrade = CreateMachine(machines.transform, "升級機（花錢升級）", machineBase + new Vector3(-2f, 0f, 0f),
            Machine.MachineType.UpgradeEquipment, new Color(0.25f, 0.5f, 0.9f));
        GameObject craft = CreateMachine(machines.transform, "裝備製造機（礦物合成）", machineBase + new Vector3(2f, 0f, 0f),
            Machine.MachineType.CraftEquipment, new Color(0.95f, 0.55f, 0.15f));
        GameObject repay = CreateMachine(machines.transform, "還款機", machineBase + new Vector3(6f, 0f, 0f),
            Machine.MachineType.RepayDebt, new Color(0.85f, 0.2f, 0.2f));

        SetupCraftRecipes(craft.GetComponent<Machine>(), ores);

        // ---- 安全區 ----
        GameObject safeZones = NewChild(root.transform, "安全區", Vector3.zero);
        CreateSafeZone(safeZones.transform, "安全區（起點）", start, new Vector3(26f, 8f, 26f));
        for (int i = 1; i < 4; i++)
            CreateSafeZone(safeZones.transform, "安全區（第 " + (i + 1) + " 關入口）", entries[i], new Vector3(14f, 8f, 14f));

        // ---- 關卡 ----
        GameObject levels = NewChild(root.transform, "關卡", Vector3.zero);
        LevelController[] controllers = new LevelController[4];
        for (int i = 0; i < 4; i++)
            controllers[i] = CreateLevel(levels.transform, i, entries[i], ores, true);

        // 串起來：第 N 關 → 第 N+1 關
        for (int i = 0; i < 3; i++)
        {
            SerializedObject so = new SerializedObject(controllers[i]);
            so.FindProperty("nextLevel").objectReferenceValue = controllers[i + 1];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    /// <summary>一個關卡一個場景：在目前開啟的場景建立這一關需要的所有東西。</summary>
    /// <summary>在現成的大廳場景放機台與三個礦坑傳送點（排在玩家出生點前方，位置之後可以拖曳調整）。</summary>
    private static void BuildLobbyScene(Dictionary<string, OreData> ores)
    {
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "MineVR 設定");

        Vector3 start, forward;
        GetRuntimeSpawn(out start, out forward);
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        GameObject machines = NewChild(root.transform, "機台", Vector3.zero);
        Vector3 machineBase = start + forward * 6f;
        CreateMachine(machines.transform, "販賣機（賣礦）", machineBase - right * 6f,
            Machine.MachineType.SellOre, new Color(0.2f, 0.75f, 0.35f));
        CreateMachine(machines.transform, "升級機（花錢升級）", machineBase - right * 2f,
            Machine.MachineType.UpgradeEquipment, new Color(0.25f, 0.5f, 0.9f));
        GameObject craft = CreateMachine(machines.transform, "裝備製造機（礦物合成）", machineBase + right * 2f,
            Machine.MachineType.CraftEquipment, new Color(0.95f, 0.55f, 0.15f));
        CreateMachine(machines.transform, "還款機", machineBase + right * 6f,
            Machine.MachineType.RepayDebt, new Color(0.85f, 0.2f, 0.2f));
        SetupCraftRecipes(craft.GetComponent<Machine>(), ores);

        // 三個礦坑傳送點（教學關不放）。Level1 = 第 2 關，所以要先玩到第 2 關才解鎖
        GameObject portals = NewChild(root.transform, "傳送點", Vector3.zero);
        Vector3 portalBase = start + forward * 14f;
        for (int i = 1; i < SceneNames.Length; i++)
            CreateTeleport(portals.transform, "傳送點（" + LevelTitles[i] + "）", portalBase + right * ((i - 2) * 6f),
                SceneNames[i], LevelTitles[i], i + 1, new Color(0.6f, 0.3f, 0.9f));

        // 回到剛才待的礦坑（賣完礦、升級完要能回去；教學關也是靠它回去完成）
        CreateTeleport(portals.transform, "傳送點（回到礦坑）", portalBase + right * -12f,
            Machine.LastMineMarker, "上次的礦坑", 1, new Color(0.3f, 0.8f, 0.9f));

        CreateSafeZone(NewChild(root.transform, "安全區", Vector3.zero).transform, "安全區（大廳）",
            start + forward * 8f, new Vector3(60f, 10f, 60f));

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static void BuildLevelScene(int index, Dictionary<string, OreData> ores)
    {
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "MineVR 設定");

        // 以玩家出生點為基準：機台排在玩家面前，位置只是預設值，之後可以直接拖曳
        Vector3 start, forward;
        GetRuntimeSpawn(out start, out forward);
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        // ---- 傳送點：礦坑裡不放機台，賣礦、升級、合成、還債都在交易大廳 ----
        GameObject portals = NewChild(root.transform, "傳送點", Vector3.zero);
        Vector3 portalPos = start + forward * 7f;
        CreateTeleport(portals.transform, "傳送點（回交易大廳）", portalPos,
            HallSceneName, "交易大廳", 1, new Color(0.6f, 0.3f, 0.9f));

        // ---- 安全區（涵蓋出生點與傳送點）----
        GameObject safeZones = NewChild(root.transform, "安全區", Vector3.zero);
        CreateSafeZone(safeZones.transform, "安全區（入口）", start + forward * 4f, new Vector3(30f, 8f, 30f));

        // ---- 關卡控制器 ----
        GameObject levels = NewChild(root.transform, "關卡", Vector3.zero);
        LevelController controller = CreateLevel(levels.transform, index, start, ores, false);

        // 第 4 關：毒氣閥門，擺在玩家前方一排
        if (index == 3)
        {
            GameObject sources = NewChild(controller.transform, "毒氣源頭", start);
            for (int i = 0; i < 3; i++)
            {
                Vector3 position = start + forward * (16f + i * 4f) + right * ((i - 1) * 9f);
                CreateGasValve(sources.transform, "毒氣源頭 " + (i + 1), position);
            }
        }

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    /// <summary>
    /// 建立一個關卡（LevelController、入口、毒氣系統、教學提示）。
    /// multiArea = true：舊的「單一場景四個區域」做法（過關後傳送到下一區）；
    /// false：一個關卡一個場景（過關後載入下一個場景）。
    /// </summary>
    private static LevelController CreateLevel(Transform parent, int index, Vector3 entryPosition,
        Dictionary<string, OreData> ores, bool multiArea)
    {
        LevelObjectiveType[] objectives =
        {
            LevelObjectiveType.Tutorial,
            LevelObjectiveType.UpgradeEquipment,
            LevelObjectiveType.DeliverOre,
            LevelObjectiveType.PayOffDebt
        };

        GameObject levelObject = NewChild(parent, "第 " + (index + 1) + " 關 " + LevelTitles[index], entryPosition);
        GameObject entry = NewChild(levelObject.transform, "入口（重生點）", entryPosition + Vector3.up * 1.2f);

        GasSystem gas = null;
        if (index > 0)
        {
            GameObject gasObject = NewChild(levelObject.transform, "毒氣系統", entryPosition);
            gas = gasObject.AddComponent<GasSystem>();
            SerializedObject gasSo = new SerializedObject(gas);
            gasSo.FindProperty("requiredEquipmentLevel").intValue = index + 1;
            gasSo.ApplyModifiedPropertiesWithoutUndo();
        }

        LevelController controller = levelObject.AddComponent<LevelController>();
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("levelIndex").intValue = index + 1;
        so.FindProperty("levelTitle").stringValue = LevelTitles[index];
        so.FindProperty("objective").enumValueIndex = (int)objectives[index];
        so.FindProperty("isStartLevel").boolValue = !multiArea || index == 0;
        so.FindProperty("entryPoint").objectReferenceValue = entry.transform;
        so.FindProperty("gas").objectReferenceValue = gas;
        so.FindProperty("isFinalLevel").boolValue = index == 3;
        so.FindProperty("transition").enumValueIndex =
            (int)(multiArea ? LevelTransition.TeleportToNext : LevelTransition.LoadScene);
        so.FindProperty("nextSceneName").stringValue = (!multiArea && index < 3) ? SceneNames[index + 1] : "";

        if (index == 0)
        {
            so.FindProperty("openingMessage").stringValue = "歡迎加入金脈集團，您的自由，就藏在下一塊礦石裡。";
        }
        else if (index == 2)
        {
            so.FindProperty("deliverOre").objectReferenceValue = ores["Gold"];
            so.FindProperty("deliverAmount").intValue = 5;
            so.FindProperty("openingMessage").stringValue = "中礦坑有分岔礦道，請留意毒氣與回程時間。";
        }
        else if (index == 3)
        {
            so.FindProperty("openingMessage").stringValue = "大礦坑的毒氣源頭仍在擴散，先找到閥門關閉它。";
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        if (index == 0)
        {
            TutorialGuide guide = levelObject.AddComponent<TutorialGuide>();
            SerializedObject guideSo = new SerializedObject(guide);
            guideSo.FindProperty("level").objectReferenceValue = controller;
            guideSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 舊的單一場景做法：第 4 關的毒氣源頭掛在第 4 關底下
        if (multiArea && index == 3)
        {
            GameObject sources = NewChild(levelObject.transform, "毒氣源頭", entryPosition);
            for (int i = 0; i < 3; i++)
                CreateGasValve(sources.transform, "毒氣源頭 " + (i + 1),
                    entryPosition + new Vector3((i - 1) * 9f, 0f, 12f + i * 3f));
        }

        return controller;
    }

    private static void SetupCraftRecipes(Machine machine, Dictionary<string, OreData> ores)
    {
        // 升到 Lv.2 ~ Lv.5 需要的材料
        string[][][] recipes =
        {
            new[] { new[] { "Coal", "5" }, new[] { "Copper", "3" } },
            new[] { new[] { "Copper", "5" }, new[] { "Iron", "4" } },
            new[] { new[] { "Iron", "6" }, new[] { "Lapis", "3" }, new[] { "Redstone", "3" } },
            new[] { new[] { "Gold", "5" }, new[] { "Emerald", "3" }, new[] { "Diamond", "2" } },
        };

        SerializedObject so = new SerializedObject(machine);
        SerializedProperty list = so.FindProperty("recipes");
        list.arraySize = recipes.Length;

        for (int r = 0; r < recipes.Length; r++)
        {
            SerializedProperty recipe = list.GetArrayElementAtIndex(r);
            recipe.FindPropertyRelative("targetLevel").intValue = r + 2;
            recipe.FindPropertyRelative("money").intValue = 0;

            SerializedProperty costs = recipe.FindPropertyRelative("ores");
            costs.arraySize = recipes[r].Length;
            for (int c = 0; c < recipes[r].Length; c++)
            {
                SerializedProperty cost = costs.GetArrayElementAtIndex(c);
                cost.FindPropertyRelative("ore").objectReferenceValue = ores[recipes[r][c][0]];
                cost.FindPropertyRelative("amount").intValue = int.Parse(recipes[r][c][1]);
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject CreateTeleport(Transform parent, string objectName, Vector3 position,
        string targetScene, string label, int requiredLevel, Color color)
    {
        GameObject portal = CreateMachine(parent, objectName, position, Machine.MachineType.Teleport, color);
        SerializedObject so = new SerializedObject(portal.GetComponent<Machine>());
        so.FindProperty("targetScene").stringValue = targetScene;
        so.FindProperty("targetLabel").stringValue = label;
        so.FindProperty("requiredLevel").intValue = requiredLevel;
        so.ApplyModifiedPropertiesWithoutUndo();
        return portal;
    }

    private static GameObject CreateMachine(Transform parent, string objectName, Vector3 position,
        Machine.MachineType type, Color color)
    {
        GameObject machine = NewChild(parent, objectName, position);

        // 外觀：先用有顏色的方塊代替，之後換成正式的機台模型即可
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "外觀（可替換）";
        visual.transform.SetParent(machine.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        visual.transform.localScale = new Vector3(2f, 2f, 1.2f);
        Renderer renderer = visual.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = GetColorMaterial("Machine_" + type, color);

        // 互動範圍（Trigger）：包住機台前方
        BoxCollider trigger = machine.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1.2f, 0f);
        trigger.size = new Vector3(6f, 3f, 6f);

        Machine component = machine.AddComponent<Machine>();
        SerializedObject so = new SerializedObject(component);
        so.FindProperty("type").enumValueIndex = (int)type;
        so.ApplyModifiedPropertiesWithoutUndo();

        return machine;
    }

    private static void CreateSafeZone(Transform parent, string objectName, Vector3 position, Vector3 size)
    {
        GameObject zone = NewChild(parent, objectName, position);
        BoxCollider trigger = zone.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, size.y * 0.5f, 0f);
        trigger.size = size;
        zone.AddComponent<SafeZone>();
    }

    private static void CreateGasValve(Transform parent, string objectName, Vector3 position)
    {
        GameObject valve = NewChild(parent, objectName, position);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.name = "外觀（可替換）";
        visual.transform.SetParent(valve.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        visual.transform.localScale = new Vector3(1f, 1f, 1f);
        Renderer renderer = visual.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = GetColorMaterial("GasValve", new Color(0.6f, 0.85f, 0.2f));

        BoxCollider trigger = valve.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1f, 0f);
        trigger.size = new Vector3(4f, 3f, 4f);

        GasSource source = valve.AddComponent<GasSource>();
        SerializedObject sourceSo = new SerializedObject(source);
        sourceSo.FindProperty("extraRate").floatValue = 0.4f;
        sourceSo.ApplyModifiedPropertiesWithoutUndo();

        Machine machine = valve.AddComponent<Machine>();
        SerializedObject machineSo = new SerializedObject(machine);
        machineSo.FindProperty("type").enumValueIndex = (int)Machine.MachineType.SealGasSource;
        machineSo.FindProperty("gasSource").objectReferenceValue = source;
        machineSo.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ 掉落物指定

    /// <summary>
    /// 算出玩家「實際開始遊戲時」會站的位置與面向。
    /// PlayerController 開始時若 spawnNearGeneratedMine 開著，會把玩家搬到礦洞外殼中心、面向 +X，
    /// 所以不能直接用場景裡存的玩家位置。這裡照 PlayerController.SpawnNearGeneratedMine 的邏輯重算一次。
    /// </summary>
    private static void GetRuntimeSpawn(out Vector3 position, out Vector3 forward)
    {
        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        position = player != null ? player.transform.position : Vector3.zero;
        forward = Vector3.forward;
        if (player != null)
        {
            Vector3 flat = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
            if (flat.sqrMagnitude > 0.01f)
                forward = flat.normalized;
        }

        if (player == null)
            return;
        SerializedObject so = new SerializedObject(player);
        SerializedProperty spawnFlag = so.FindProperty("spawnNearGeneratedMine");
        if (spawnFlag == null || !spawnFlag.boolValue)
            return;

        Minable[] minables = Object.FindObjectsByType<Minable>(FindObjectsSortMode.None);
        Minable anchor = null;
        for (int i = 0; i < minables.Length; i++)
        {
            if (minables[i].IsVoxelChunk) { anchor = minables[i]; break; }
        }
        if (anchor == null || anchor.transform.parent == null)
            return;

        Transform mineRoot = anchor.transform.parent;
        MeshCollider shell = mineRoot.GetComponent<MeshCollider>();
        if (shell == null)
            return;

        Bounds shellBounds = shell.bounds;
        Minable center = anchor;
        float best = float.MaxValue;
        for (int i = 0; i < minables.Length; i++)
        {
            Minable c = minables[i];
            if (!c.IsVoxelChunk || c.transform.parent != mineRoot)
                continue;
            MeshCollider mc = c.GetComponent<MeshCollider>();
            if (mc == null)
                continue;
            Vector3 offset = mc.bounds.center - shellBounds.center;
            float d = offset.x * offset.x + offset.z * offset.z;
            if (d < best) { best = d; center = c; }
        }

        MeshCollider floor = center.GetComponent<MeshCollider>();
        if (floor == null)
            return;

        position = new Vector3(shellBounds.center.x, floor.bounds.max.y + 0.05f, shellBounds.center.z);
        forward = Vector3.right; // yaw = 90
    }

    /// <summary>
    /// 把掉落物指定給還沒設定的 Minable。forcedZone >= 0：整個場景都用該關的礦石表（一個關卡一個場景）；
    /// -1：依石塊離哪一區最近決定（舊的單一場景做法）。
    /// </summary>
    private static int AssignDrops(Dictionary<string, GameObject> drops, int forcedZone)
    {
        // 各區的中心點，石塊離哪一區最近就用那一區的礦石表
        PlayerController playerController = Object.FindFirstObjectByType<PlayerController>();
        Vector3[] centers = new Vector3[4];
        centers[0] = playerController != null ? playerController.transform.position : Vector3.zero;
        for (int i = 1; i < 4; i++)
        {
            GameObject area = GameObject.Find(AreaObjectNames[i]);
            centers[i] = area != null ? area.transform.position : centers[0];
        }

        Minable[] minables = Object.FindObjectsByType<Minable>(FindObjectsSortMode.None);
        System.Random random = new System.Random(20260101); // 固定種子：每次執行結果一樣
        int assigned = 0;

        foreach (Minable minable in minables)
        {
            SerializedObject so = new SerializedObject(minable);
            SerializedProperty drop = so.FindProperty("dropPrefab");
            if (drop == null)
                continue;

            // 已經指定了「可以撿的掉落物」就不動；指定的是沒有 OrePickup 的（例如只有外觀的）就換掉
            GameObject currentDrop = drop.objectReferenceValue as GameObject;
            if (currentDrop != null && currentDrop.GetComponentInChildren<OrePickup>(true) != null)
                continue;

            int zone = 0;
            float best = float.MaxValue;
            for (int i = 0; forcedZone < 0 && i < centers.Length; i++)
            {
                float distance = (minable.transform.position - centers[i]).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    zone = i;
                }
            }

            if (forcedZone >= 0)
                zone = Mathf.Clamp(forcedZone, 0, OreTables.Length - 1);

            string[] table = OreTables[zone];
            string key = table[random.Next(table.Length)];
            GameObject prefab;
            if (!drops.TryGetValue(key, out prefab))
                continue;

            drop.objectReferenceValue = prefab;
            so.ApplyModifiedProperties();
            assigned++;
        }

        if (assigned > 0)
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        return assigned;
    }

    // ------------------------------------------------------------------ 小工具

    private static Vector3 FindEntry(string roadName, string areaName, Vector3 fallback)
    {
        GameObject road = GameObject.Find(roadName);
        if (road != null)
        {
            Renderer[] renderers = road.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);

                // 道路中心、路面高度
                return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }

            return road.transform.position;
        }

        GameObject area = GameObject.Find(areaName);
        return area != null ? area.transform.position : fallback;
    }

    private static GameObject NewChild(Transform parent, string objectName, Vector3 worldPosition)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        child.transform.position = worldPosition;
        return child;
    }

    private static Material GetColorMaterial(string materialName, Color color)
    {
        EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        material = new Material(shader);
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string folder = System.IO.Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder);
    }
}
