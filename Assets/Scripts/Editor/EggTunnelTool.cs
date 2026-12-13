using System;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System.Collections.Generic;

public class EggTunnelTool : EditorWindow
{
    const int StoneChunkSize = 8;

    [Serializable]
    class MineralSpawnSettings
    {
        public GameObject prefab;
        public float weight = 1f;
        public int minClusterSize = 1;
        public int maxClusterSize = 1;
    }

    [Serializable]
    class SavedMineralSettings
    {
        public string prefabGuid;
        public float weight;
        public int minClusterSize;
        public int maxClusterSize;
    }

    [Serializable]
    class SavedMineralSettingsList
    {
        public string stonePrefabGuid;
        public string materialGuid;
        public List<SavedMineralSettings> items =
            new List<SavedMineralSettings>();
    }

    int length = 100;
    int width = 100;
    int height = 30;
    int wallThickness = 3;
    int stoneLayers = 3;

    float blockSize = 1f;
    float endRadius = 0.35f;
    float mineralSpawnChance = 0.005f;
    float mineralExposureChance = 0.35f;

    Material material;
    GameObject stonePrefab;
    List<MineralSpawnSettings> mineralTypes =
        new List<MineralSpawnSettings>();
    Vector2 mineralListScrollPosition;

    static string MineralSettingsPrefsKey
    {
        get
        {
            return "EggTunnelTool.MineralTypes." + Application.dataPath;
        }
    }

    [MenuItem("Tools/Voxel Egg Tunnel Generator")]
    static void Open()
    {
        GetWindow<EggTunnelTool>("Egg Tunnel");
    }

    void OnEnable()
    {
        LoadMineralSettings();
    }

    void OnDisable()
    {
        SaveMineralSettings();
    }

    void OnGUI()
    {
        GUILayout.Label("Voxel Egg Tunnel Generator",
            EditorStyles.boldLabel);

        length = EditorGUILayout.IntField("Length (X)", length);
        width = EditorGUILayout.IntField("Width (Z)", width);
        height = EditorGUILayout.IntField("Height (Y)", height);

        EditorGUI.BeginChangeCheck();
        stonePrefab = (GameObject)EditorGUILayout.ObjectField(
            "Stone Prefab", stonePrefab, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck())
            SaveMineralSettings();

        wallThickness = EditorGUILayout.IntSlider(
            "Shell Wall Thickness", wallThickness, 1, 10);
        stoneLayers = EditorGUILayout.IntSlider(
            "Interior Floor Layers", stoneLayers, 1, 10);

        blockSize = EditorGUILayout.FloatField(
            "Block Size", blockSize);

        endRadius = EditorGUILayout.Slider(
            "End Radius", endRadius, 0.1f, 1f);

        EditorGUI.BeginChangeCheck();
        material = (Material)EditorGUILayout.ObjectField(
            "Material", material, typeof(Material), false);
        if (EditorGUI.EndChangeCheck())
            SaveMineralSettings();

        GUILayout.Space(10);
        GUILayout.Label("Mineral Generation", EditorStyles.boldLabel);
        mineralSpawnChance = EditorGUILayout.Slider(
            "Deposit Chance Per Block", mineralSpawnChance, 0f, 0.1f);
        mineralExposureChance = EditorGUILayout.Slider(
            "Chance to Protrude", mineralExposureChance, 0f, 1f);
        EditorGUILayout.HelpBox(
            "保留原本的合併外殼，石頭只沿洞內底面向上鋪設指定層數。礦脈只沿相鄰格延伸；露出型礦物由相鄰石頭支撐。權重越高越常出現；數量範圍包含最小值與最大值。",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        mineralListScrollPosition = EditorGUILayout.BeginScrollView(
            mineralListScrollPosition, GUILayout.Height(180));
        for (int i = 0; i < mineralTypes.Count; i++)
        {
            MineralSpawnSettings settings = mineralTypes[i];
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                "Mineral " + (i + 1), EditorStyles.boldLabel);
            if (GUILayout.Button("Remove", GUILayout.Width(70)))
            {
                mineralTypes.RemoveAt(i);
                SaveMineralSettings();
                i--;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                continue;
            }
            EditorGUILayout.EndHorizontal();

            settings.prefab = (GameObject)EditorGUILayout.ObjectField(
                "Prefab", settings.prefab, typeof(GameObject), false);
            settings.weight = Mathf.Max(0f, EditorGUILayout.FloatField(
                "Weight", settings.weight));
            settings.minClusterSize = Mathf.Max(1,
                EditorGUILayout.IntField("Min Cluster Size",
                    settings.minClusterSize));
            settings.maxClusterSize = Mathf.Max(
                settings.minClusterSize,
                EditorGUILayout.IntField("Max Cluster Size",
                    settings.maxClusterSize));
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();

        if (GUILayout.Button("Add Mineral Type"))
        {
            mineralTypes.Add(new MineralSpawnSettings());
            SaveMineralSettings();
        }

        if (EditorGUI.EndChangeCheck())
            SaveMineralSettings();

        GUILayout.Space(10);

        if (GUILayout.Button("Generate Egg Tunnel"))
        {
            Generate();
        }
    }

    void LoadMineralSettings()
    {
        if (!EditorPrefs.HasKey(MineralSettingsPrefsKey))
            return;

        SavedMineralSettingsList savedSettings =
            JsonUtility.FromJson<SavedMineralSettingsList>(
                EditorPrefs.GetString(MineralSettingsPrefsKey));
        if (savedSettings == null || savedSettings.items == null)
            return;

        stonePrefab = LoadAssetByGuid<GameObject>(
            savedSettings.stonePrefabGuid);
        material = LoadAssetByGuid<Material>(
            savedSettings.materialGuid);

        mineralTypes.Clear();
        foreach (SavedMineralSettings saved in savedSettings.items)
        {
            mineralTypes.Add(new MineralSpawnSettings
            {
                prefab = LoadAssetByGuid<GameObject>(saved.prefabGuid),
                weight = saved.weight,
                minClusterSize = Mathf.Max(1, saved.minClusterSize),
                maxClusterSize = Mathf.Max(
                    Mathf.Max(1, saved.minClusterSize),
                    saved.maxClusterSize)
            });
        }
    }

    void SaveMineralSettings()
    {
        SavedMineralSettingsList savedSettings =
            new SavedMineralSettingsList
            {
                stonePrefabGuid = GetAssetGuid(stonePrefab),
                materialGuid = GetAssetGuid(material)
            };
        foreach (MineralSpawnSettings settings in mineralTypes)
        {
            savedSettings.items.Add(new SavedMineralSettings
            {
                prefabGuid = GetAssetGuid(settings.prefab),
                weight = settings.weight,
                minClusterSize = settings.minClusterSize,
                maxClusterSize = settings.maxClusterSize
            });
        }

        EditorPrefs.SetString(
            MineralSettingsPrefsKey,
            JsonUtility.ToJson(savedSettings));
    }

    static string GetAssetGuid(UnityEngine.Object asset)
    {
        if (asset == null)
            return string.Empty;

        string assetPath = AssetDatabase.GetAssetPath(asset);
        return string.IsNullOrEmpty(assetPath)
            ? string.Empty
            : AssetDatabase.AssetPathToGUID(assetPath);
    }

    static T LoadAssetByGuid<T>(string guid)
        where T : UnityEngine.Object
    {
        if (string.IsNullOrEmpty(guid))
            return null;

        string assetPath = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(assetPath)
            ? null
            : AssetDatabase.LoadAssetAtPath<T>(assetPath);
    }

    void Generate()
    {
        length = Mathf.Max(5, length);
        width = Mathf.Max(5, width);
        height = Mathf.Max(5, height);
        blockSize = Mathf.Max(0.01f, blockSize);
        wallThickness = Mathf.Clamp(wallThickness, 1, 10);
        stoneLayers = Mathf.Clamp(stoneLayers, 1, 10);

        GameObject root = new GameObject("Generated_Egg_Tunnel");

        Undo.RegisterCreatedObjectUndo(root,
            "Generate Egg Tunnel");

        HashSet<Vector3Int> blocks =
            new HashSet<Vector3Int>();

        float ry = height / 2f;
        float rz = width / 2f;

        int startX = -length / 2;
        int endX = length / 2;

        // Horizontal egg-shaped shell
        for (int x = startX; x <= endX; x++)
        {
            float t = Mathf.Abs((float)x) / (length / 2f);

            float scale = Mathf.Sqrt(
                Mathf.Max(0.01f,
                1f - (1f - endRadius * endRadius) * t * t)
            );

            float currentRy = ry * scale;
            float currentRz = rz * scale;

            for (int y = -height / 2; y <= height / 2; y++)
            {
                for (int z = -width / 2; z <= width / 2; z++)
                {
                    float dy = y / currentRy;
                    float dz = z / currentRz;

                    float d = dy * dy + dz * dz;

                    float thickness = wallThickness /
                        Mathf.Min(currentRy, currentRz);

                    float innerRadius =
                        Mathf.Max(0f, 1f - thickness);

                    if (d <= 1f &&
                        d >= innerRadius * innerRadius)
                    {
                        // Open left entrance
                        if (x == startX)
                            continue;

                        blocks.Add(new Vector3Int(x, y, z));
                    }
                }
            }
        }

        BuildMesh(root, blocks);

        HashSet<Vector3Int> floorBlocks =
            GenerateInteriorFloorBlocks(startX, endX, ry, rz);
        HashSet<Vector3Int> replacedMineralBlocks;
        Dictionary<Vector3Int, GameObject> mineralBlocks =
            GenerateMineralClusters(floorBlocks, out replacedMineralBlocks);
        HashSet<Vector3Int> stoneBlocks =
            new HashSet<Vector3Int>(floorBlocks);
        stoneBlocks.ExceptWith(replacedMineralBlocks);

        if (stonePrefab != null)
            BuildMineableStoneChunks(root, stoneBlocks, stonePrefab);
        else if (stoneBlocks.Count > 0)
        {
            GameObject floorMesh = new GameObject("Interior_Floor");
            floorMesh.transform.SetParent(root.transform, false);
            BuildMesh(floorMesh, stoneBlocks);
        }

        BuildMineralPrefabs(root, mineralBlocks);
        AssetDatabase.SaveAssets();

        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        Debug.Log("Egg Tunnel Created Successfully!");
    }

    HashSet<Vector3Int> GenerateInteriorFloorBlocks(
        int startX,
        int endX,
        float ry,
        float rz)
    {
        HashSet<Vector3Int> floorBlocks =
            new HashSet<Vector3Int>();

        for (int x = startX; x <= endX; x++)
        {
            float t = Mathf.Abs((float)x) / (length / 2f);
            float scale = Mathf.Sqrt(
                Mathf.Max(0.01f,
                    1f - (1f - endRadius * endRadius) * t * t));
            float currentRy = ry * scale;
            float currentRz = rz * scale;
            float thickness = wallThickness /
                Mathf.Min(currentRy, currentRz);
            float innerRadius = Mathf.Max(0f, 1f - thickness);
            float innerRadiusSquared = innerRadius * innerRadius;

            for (int z = -width / 2; z <= width / 2; z++)
            {
                int bottomY = int.MaxValue;
                for (int y = -height / 2; y <= 0; y++)
                {
                    float dy = y / currentRy;
                    float dz = z / currentRz;
                    if (dy * dy + dz * dz < innerRadiusSquared)
                    {
                        bottomY = y;
                        break;
                    }
                }

                if (bottomY == int.MaxValue)
                    continue;

                for (int layer = 0; layer < stoneLayers; layer++)
                {
                    int y = bottomY + layer;
                    if (y > 0)
                        break;

                    float dy = y / currentRy;
                    float dz = z / currentRz;
                    if (dy * dy + dz * dz >= innerRadiusSquared)
                        break;

                    floorBlocks.Add(new Vector3Int(x, y, z));
                }
            }
        }

        return floorBlocks;
    }

    Dictionary<Vector3Int, GameObject> GenerateMineralClusters(
        HashSet<Vector3Int> blocks,
        out HashSet<Vector3Int> replacedBlocks)
    {
        replacedBlocks = new HashSet<Vector3Int>();
        List<MineralSpawnSettings> usableTypes =
            new List<MineralSpawnSettings>();
        float totalWeight = 0f;

        foreach (MineralSpawnSettings settings in mineralTypes)
        {
            if (settings.prefab == null || settings.weight <= 0f)
                continue;

            usableTypes.Add(settings);
            totalWeight += settings.weight;
        }

        Dictionary<Vector3Int, GameObject> mineralBlocks =
            new Dictionary<Vector3Int, GameObject>();
        if (usableTypes.Count == 0 || mineralSpawnChance <= 0f)
            return mineralBlocks;

        HashSet<Vector3Int> availableBlocks =
            new HashSet<Vector3Int>(blocks);
        List<Vector3Int> shuffledBlocks =
            new List<Vector3Int>(blocks);

        for (int i = shuffledBlocks.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            Vector3Int temp = shuffledBlocks[i];
            shuffledBlocks[i] = shuffledBlocks[swapIndex];
            shuffledBlocks[swapIndex] = temp;
        }

        Vector3Int[] directions =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1)
        };

        foreach (Vector3Int seed in shuffledBlocks)
        {
            if (!availableBlocks.Contains(seed) ||
                UnityEngine.Random.value >= mineralSpawnChance)
                continue;

            MineralSpawnSettings settings =
                ChooseMineralType(usableTypes, totalWeight);
            int minSize = Mathf.Max(1, settings.minClusterSize);
            int maxSize = Mathf.Max(minSize, settings.maxClusterSize);
            int targetSize = UnityEngine.Random.Range(minSize, maxSize + 1);

            List<Vector3Int> cluster = new List<Vector3Int>();
            List<Vector3Int> frontier = new List<Vector3Int>();
            HashSet<Vector3Int> addedToFrontier =
                new HashSet<Vector3Int>();

            cluster.Add(seed);
            availableBlocks.Remove(seed);

            while (cluster.Count < targetSize)
            {
                Vector3Int latest = cluster[cluster.Count - 1];
                for (int i = 0; i < directions.Length; i++)
                {
                    Vector3Int neighbor = latest + directions[i];
                    if (availableBlocks.Contains(neighbor) &&
                        addedToFrontier.Add(neighbor))
                        frontier.Add(neighbor);
                }

                if (frontier.Count == 0)
                    break;

                int frontierIndex =
                    UnityEngine.Random.Range(0, frontier.Count);
                Vector3Int next = frontier[frontierIndex];
                frontier.RemoveAt(frontierIndex);

                if (!availableBlocks.Remove(next))
                    continue;

                cluster.Add(next);
            }

            Vector3Int exposureOffset = GetTunnelInwardDirection(seed);
            bool protrudes = exposureOffset != Vector3Int.zero &&
                UnityEngine.Random.value < mineralExposureChance;

            if (protrudes)
            {
                foreach (Vector3Int block in cluster)
                {
                    Vector3Int exposedBlock = block + exposureOffset;
                    if (blocks.Contains(exposedBlock) ||
                        mineralBlocks.ContainsKey(exposedBlock))
                    {
                        protrudes = false;
                        break;
                    }
                }
            }

            foreach (Vector3Int block in cluster)
            {
                Vector3Int mineralPosition = protrudes
                    ? block + exposureOffset
                    : block;
                mineralBlocks.Add(mineralPosition, settings.prefab);
                if (!protrudes)
                    replacedBlocks.Add(block);
            }
        }

        return mineralBlocks;
    }

    Vector3Int GetTunnelInwardDirection(Vector3Int block)
    {
        float normalizedY = Mathf.Abs(block.y) / (height / 2f);
        float normalizedZ = Mathf.Abs(block.z) / (width / 2f);

        if (normalizedY >= normalizedZ && block.y != 0)
            return new Vector3Int(0, -Math.Sign(block.y), 0);
        if (block.z != 0)
            return new Vector3Int(0, 0, -Math.Sign(block.z));

        return Vector3Int.zero;
    }

    MineralSpawnSettings ChooseMineralType(
        List<MineralSpawnSettings> usableTypes,
        float totalWeight)
    {
        float choice = UnityEngine.Random.value * totalWeight;
        foreach (MineralSpawnSettings settings in usableTypes)
        {
            choice -= settings.weight;
            if (choice <= 0f)
                return settings;
        }

        return usableTypes[usableTypes.Count - 1];
    }

    void BuildPrefabBlocks(
        GameObject root,
        HashSet<Vector3Int> blocks,
        GameObject prefab)
    {
        foreach (Vector3Int block in blocks)
        {
            GameObject instance =
                InstantiateBlock(root.transform, prefab, block);
            ConfigureMineablePrefab(instance, prefab);
        }
    }

    void BuildMineableStoneChunks(
        GameObject root,
        HashSet<Vector3Int> blocks,
        GameObject prefab)
    {
        MeshFilter sourceFilter = prefab.GetComponent<MeshFilter>();
        MeshRenderer sourceRenderer = prefab.GetComponent<MeshRenderer>();
        Mesh sourceMesh = sourceFilter != null
            ? sourceFilter.sharedMesh
            : null;
        Material[] sourceMaterials = sourceRenderer != null
            ? sourceRenderer.sharedMaterials
            : new Material[0];

        if (sourceMesh == null || sourceRenderer == null ||
            sourceMesh.subMeshCount != 1 || sourceMaterials.Length != 1)
        {
            Debug.LogWarning(
                "Stone prefab needs a root MeshFilter and a single mesh material to use chunk rendering. Falling back to individual prefabs.",
                prefab);
            BuildPrefabBlocks(root, blocks, prefab);
            return;
        }

        Transform crackTransform = prefab.transform.Find("Crack");
        MeshFilter crackFilter = crackTransform != null
            ? crackTransform.GetComponent<MeshFilter>()
            : null;
        MeshRenderer crackRenderer = crackTransform != null
            ? crackTransform.GetComponent<MeshRenderer>()
            : null;

        GameObject particlePrefab;
        Quaternion particleRotation;
        GetMiningParticleInfo(
            prefab, out particlePrefab, out particleRotation);

        Dictionary<Vector2Int, List<Vector3Int>> chunks =
            new Dictionary<Vector2Int, List<Vector3Int>>();
        foreach (Vector3Int block in blocks)
        {
            Vector2Int key = new Vector2Int(
                Mathf.FloorToInt(block.x / (float)StoneChunkSize),
                Mathf.FloorToInt(block.z / (float)StoneChunkSize));
            List<Vector3Int> chunkBlocks;
            if (!chunks.TryGetValue(key, out chunkBlocks))
            {
                chunkBlocks = new List<Vector3Int>();
                chunks.Add(key, chunkBlocks);
            }

            chunkBlocks.Add(block);
        }

        foreach (KeyValuePair<Vector2Int, List<Vector3Int>> chunk in chunks)
        {
            GameObject chunkObject = new GameObject(
                "MineableStoneChunk_" + chunk.Key.x + "_" + chunk.Key.y);
            chunkObject.transform.SetParent(root.transform, false);

            chunkObject.AddComponent<MeshFilter>();
            chunkObject.AddComponent<MeshRenderer>();
            chunkObject.AddComponent<MeshCollider>();
            Minable minable = chunkObject.AddComponent<Minable>();

            Mesh crackMesh = crackFilter != null
                ? crackFilter.sharedMesh
                : null;
            Material crackMaterial = crackRenderer != null
                ? crackRenderer.sharedMaterial
                : null;

            Mesh mesh = minable.ConfigureVoxelChunk(
                chunk.Value.ToArray(),
                blockSize,
                Vector3.Scale(
                    prefab.transform.localScale,
                    Vector3.one * blockSize),
                sourceMesh,
                sourceMaterials,
                crackMesh,
                crackMaterial,
                particlePrefab,
                particleRotation);

            string path = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/GeneratedEggTunnels/StoneChunkMesh.asset");
            AssetDatabase.CreateAsset(mesh, path);
        }
    }

    void BuildMineralPrefabs(
        GameObject root,
        Dictionary<Vector3Int, GameObject> mineralBlocks)
    {
        foreach (KeyValuePair<Vector3Int, GameObject> mineral in mineralBlocks)
        {
            GameObject instance = InstantiateBlock(
                root.transform, mineral.Value, mineral.Key);
            ConfigureMineablePrefab(instance, mineral.Value);
        }
    }

    void ConfigureMineablePrefab(
        GameObject instance,
        GameObject prefab)
    {
        Minable minable = instance.GetComponent<Minable>();
        if (minable == null)
            minable = Undo.AddComponent<Minable>(instance);

        GameObject particlePrefab;
        Quaternion particleRotation;
        GetMiningParticleInfo(
            prefab, out particlePrefab, out particleRotation);
        minable.ConfigureMiningEffects(
            particlePrefab, particleRotation);

        Collider[] colliders =
            instance.GetComponentsInChildren<Collider>(true);
        foreach (Collider item in colliders)
        {
            if (item.gameObject != instance)
                item.enabled = false;
        }

        ParticleSystem[] particleSystems =
            instance.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem item in particleSystems)
        {
            if (item.gameObject != instance)
            {
                item.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                item.gameObject.SetActive(false);
            }
        }
    }

    static void GetMiningParticleInfo(
        GameObject prefab,
        out GameObject particlePrefab,
        out Quaternion particleRotation)
    {
        ParticleSystem particleSystem =
            prefab.GetComponentInChildren<ParticleSystem>(true);
        if (particleSystem == null)
        {
            particlePrefab = null;
            particleRotation = Quaternion.identity;
            return;
        }

        GameObject sourcePrefab =
            PrefabUtility.GetCorrespondingObjectFromSource(
                particleSystem.gameObject) as GameObject;
        particlePrefab = sourcePrefab != null
            ? sourcePrefab
            : particleSystem.gameObject;
        particleRotation = particleSystem.transform.localRotation;
    }

    GameObject InstantiateBlock(
        Transform parent,
        GameObject prefab,
        Vector3Int block)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(
            prefab, parent);
        if (instance == null)
            throw new InvalidOperationException(
                "Could not instantiate prefab: " + prefab.name);

        instance.transform.localPosition =
            ((Vector3)block + Vector3.one * 0.5f) * blockSize;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale =
            Vector3.Scale(prefab.transform.localScale,
                Vector3.one * blockSize);
        return instance;
    }

    void BuildMesh(GameObject root,
        HashSet<Vector3Int> blocks)
    {
        List<Vector3> vertices = new List<Vector3>();
        // 六個面都相同，每個外露面對應完整 0~1 UV
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        Vector2[] faceUvs =
        {
            new Vector2(0, 0),
            new Vector2(0, 1),
            new Vector2(1, 1),
            new Vector2(1, 0)
        };

        Vector3Int[] dirs =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0,0,1),
            new Vector3Int(0,0,-1)
        };

        Vector3[,] corners =
        {
            {
                new Vector3(1,0,0),
                new Vector3(1,1,0),
                new Vector3(1,1,1),
                new Vector3(1,0,1)
            },
            {
                new Vector3(0,0,1),
                new Vector3(0,1,1),
                new Vector3(0,1,0),
                new Vector3(0,0,0)
            },
            {
                new Vector3(0,1,1),
                new Vector3(1,1,1),
                new Vector3(1,1,0),
                new Vector3(0,1,0)
            },
            {
                new Vector3(0,0,0),
                new Vector3(1,0,0),
                new Vector3(1,0,1),
                new Vector3(0,0,1)
            },
            {
                new Vector3(1,0,1),
                new Vector3(1,1,1),
                new Vector3(0,1,1),
                new Vector3(0,0,1)
            },
            {
                new Vector3(0,0,0),
                new Vector3(0,1,0),
                new Vector3(1,1,0),
                new Vector3(1,0,0)
            }
        };

        foreach (Vector3Int b in blocks)
        {
            for (int f = 0; f < 6; f++)
            {
                if (blocks.Contains(b + dirs[f]))
                    continue;

                int index = vertices.Count;

                for (int i = 0; i < 4; i++)
                {
                    vertices.Add(
                        ((Vector3)b + corners[f, i]) * blockSize);

                    // 填入四個頂點對應的 0~1 UV
                    uvs.Add(faceUvs[i]);
                }

                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);

                triangles.Add(index);
                triangles.Add(index + 2);
                triangles.Add(index + 3);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "EggTunnelMesh";
        mesh.indexFormat = IndexFormat.UInt32;

        mesh.SetVertices(vertices);
        // 寫入 UV0 讓 1x1x1 方塊材質正常展開
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        MeshFilter mf = root.AddComponent<MeshFilter>();
        MeshRenderer mr = root.AddComponent<MeshRenderer>();
        MeshCollider mc = root.AddComponent<MeshCollider>();

        mf.sharedMesh = mesh;
        mc.sharedMesh = mesh;

        if (material != null)
            mr.sharedMaterial = material;

        // Save generated mesh as a project asset
        string folder = "Assets/GeneratedEggTunnels";

        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(
                "Assets", "GeneratedEggTunnels");

        string path = AssetDatabase.GenerateUniqueAssetPath(
            folder + "/EggTunnelMesh.asset");

        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
    }
}