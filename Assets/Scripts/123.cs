
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System.Collections.Generic;

public class EggTunnelTool : EditorWindow
{
    int length = 100;
    int width = 100;
    int height = 30;
    int wallThickness = 3;

    float blockSize = 1f;
    float endRadius = 0.35f;

    Material material;

    [MenuItem("Tools/Voxel Egg Tunnel Generator")]
    static void Open()
    {
        GetWindow<EggTunnelTool>("Egg Tunnel");
    }

    void OnGUI()
    {
        GUILayout.Label("Voxel Egg Tunnel Generator",
            EditorStyles.boldLabel);

        length = EditorGUILayout.IntField("Length (X)", length);
        width = EditorGUILayout.IntField("Width (Z)", width);
        height = EditorGUILayout.IntField("Height (Y)", height);

        wallThickness = EditorGUILayout.IntSlider(
            "Wall Thickness", wallThickness, 1, 10);

        blockSize = EditorGUILayout.FloatField(
            "Block Size", blockSize);

        endRadius = EditorGUILayout.Slider(
            "End Radius", endRadius, 0.1f, 1f);

        material = (Material)EditorGUILayout.ObjectField(
            "Material", material, typeof(Material), false);

        GUILayout.Space(10);

        if (GUILayout.Button("Generate Egg Tunnel"))
        {
            Generate();
        }
    }

    void Generate()
    {
        length = Mathf.Max(10, length);
        width = Mathf.Max(10, width);
        height = Mathf.Max(25, height);
        blockSize = Mathf.Max(0.01f, blockSize);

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

        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        Debug.Log("Egg Tunnel Created Successfully!");
    }

    void BuildMesh(GameObject root,
        HashSet<Vector3Int> blocks)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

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
                        (Vector3)b + corners[f, i]
                        * blockSize);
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
