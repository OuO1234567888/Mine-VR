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

    // ------------------------------------------------------------------ 選單

    [MenuItem("MineVR/一鍵全部設定")]
    public static void SetupAll()
    {
        if (!ConfirmScene())
            return;

        Dictionary<string, OreData> ores = CreateOreAssets();
        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);
        BuildSceneObjects(ores);
        int assigned = AssignDrops(drops);

        EditorUtility.DisplayDialog("MineVR",
            "設定完成！\n\n• 礦石資料：" + ores.Count + " 種（Assets/Data/Ores）\n" +
            "• 掉落物 Prefab：" + drops.Count + " 個（Assets/Prefabs/Drops）\n" +
            "• 已指定掉落物的石塊：" + assigned + " 個\n\n" +
            "請按 Ctrl+S 存檔。機台、安全區、關卡入口的位置只是預設值，請在場景裡拖到適合的地方。",
            "好");
    }

    [MenuItem("MineVR/1. 只建立礦石資料與掉落物")]
    public static void CreateAssetsOnly()
    {
        Dictionary<string, OreData> ores = CreateOreAssets();
        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);
        EditorUtility.DisplayDialog("MineVR", "已建立 " + ores.Count + " 種礦石資料與 " + drops.Count + " 個掉落物 Prefab。", "好");
    }

    [MenuItem("MineVR/2. 只設定場景（機台、安全區、關卡）")]
    public static void SetupSceneOnly()
    {
        if (!ConfirmScene())
            return;

        Dictionary<string, OreData> ores = CreateOreAssets();
        BuildSceneObjects(ores);
        EditorUtility.DisplayDialog("MineVR", "場景物件已建立，請按 Ctrl+S 存檔。", "好");
    }

    [MenuItem("MineVR/3. 只把掉落物指定給石塊")]
    public static void AssignDropsOnly()
    {
        Dictionary<string, OreData> ores = CreateOreAssets();
        Dictionary<string, GameObject> drops = CreateDropPrefabs(ores);
        int assigned = AssignDrops(drops);
        EditorUtility.DisplayDialog("MineVR", "已指定 " + assigned + " 個石塊的掉落物，請按 Ctrl+S 存檔。", "好");
    }

    private static bool ConfirmScene()
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MainScene")
        {
            bool go = EditorUtility.DisplayDialog("MineVR",
                "目前開啟的場景是「" + scene.name + "」，不是 MainScene。\n還是要在這個場景設定嗎？",
                "繼續", "取消");
            if (!go)
                return false;
        }

        if (GameObject.Find(RootName) != null)
        {
            bool redo = EditorUtility.DisplayDialog("MineVR",
                "場景裡已經有「" + RootName + "」，代表之前設定過了。\n要刪掉重做嗎？（你手動調整的位置會被重設）",
                "刪掉重做", "取消");
            if (!redo)
                return false;

            Undo.DestroyObjectImmediate(GameObject.Find(RootName));
        }

        return true;
    }

    // ------------------------------------------------------------------ 礦石資料與掉落物

    private static Dictionary<string, OreData> CreateOreAssets()
    {
        EnsureFolder(OreFolder);
        Dictionary<string, OreData> result = new Dictionary<string, OreData>();

        foreach (OreInfo info in Ores)
        {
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

            GameObject root = new GameObject(info.key + " Drop");

            // 外觀：優先用隊友做好的礦石方塊，找不到就用有顏色的小方塊
            GameObject visual = null;
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(info.cubePath);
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

        string[] titles = { "教學", "小礦坑", "中礦坑", "大礦坑" };
        LevelObjectiveType[] objectives =
        {
            LevelObjectiveType.Tutorial,
            LevelObjectiveType.UpgradeEquipment,
            LevelObjectiveType.DeliverOre,
            LevelObjectiveType.PayOffDebt
        };

        for (int i = 0; i < 4; i++)
        {
            GameObject levelObject = NewChild(levels.transform, "第 " + (i + 1) + " 關 " + titles[i], entries[i]);
            GameObject entry = NewChild(levelObject.transform, "入口（重生點）", entries[i] + Vector3.up * 1.2f);

            GasSystem gas = null;
            if (i > 0)
            {
                GameObject gasObject = NewChild(levelObject.transform, "毒氣系統", entries[i]);
                gas = gasObject.AddComponent<GasSystem>();
                SerializedObject gasSo = new SerializedObject(gas);
                gasSo.FindProperty("requiredEquipmentLevel").intValue = i + 1;
                gasSo.ApplyModifiedPropertiesWithoutUndo();
            }

            LevelController controller = levelObject.AddComponent<LevelController>();
            controllers[i] = controller;

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("levelIndex").intValue = i + 1;
            so.FindProperty("levelTitle").stringValue = titles[i];
            so.FindProperty("objective").enumValueIndex = (int)objectives[i];
            so.FindProperty("isStartLevel").boolValue = i == 0;
            so.FindProperty("entryPoint").objectReferenceValue = entry.transform;
            so.FindProperty("gas").objectReferenceValue = gas;
            so.FindProperty("isFinalLevel").boolValue = i == 3;

            if (i == 0)
            {
                so.FindProperty("openingMessage").stringValue =
                    "歡迎加入金脈集團，您的自由，就藏在下一塊礦石裡。";
            }
            else if (i == 2)
            {
                so.FindProperty("deliverOre").objectReferenceValue = ores["Gold"];
                so.FindProperty("deliverAmount").intValue = 5;
                so.FindProperty("openingMessage").stringValue = "中礦坑有分岔礦道，請留意毒氣與回程時間。";
            }
            else if (i == 3)
            {
                so.FindProperty("openingMessage").stringValue = "大礦坑的毒氣源頭仍在擴散，先找到閥門關閉它。";
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 串起來：第 N 關 → 第 N+1 關
        for (int i = 0; i < 3; i++)
        {
            SerializedObject so = new SerializedObject(controllers[i]);
            so.FindProperty("nextLevel").objectReferenceValue = controllers[i + 1];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 教學提示放在第 1 關
        TutorialGuide guide = controllers[0].gameObject.AddComponent<TutorialGuide>();
        SerializedObject guideSo = new SerializedObject(guide);
        guideSo.FindProperty("level").objectReferenceValue = controllers[0];
        guideSo.ApplyModifiedPropertiesWithoutUndo();

        // 第 4 關：毒氣源頭（閥門），玩家要走到旁邊按 E 關掉
        GameObject sources = NewChild(controllers[3].transform, "毒氣源頭", entries[3]);
        for (int i = 0; i < 3; i++)
        {
            Vector3 offset = new Vector3((i - 1) * 9f, 0f, 12f + i * 3f);
            CreateGasValve(sources.transform, "毒氣源頭 " + (i + 1), entries[3] + offset);
        }

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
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

    private static int AssignDrops(Dictionary<string, GameObject> drops)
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
            if (drop == null || drop.objectReferenceValue != null)
                continue;

            int zone = 0;
            float best = float.MaxValue;
            for (int i = 0; i < centers.Length; i++)
            {
                float distance = (minable.transform.position - centers[i]).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    zone = i;
                }
            }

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
