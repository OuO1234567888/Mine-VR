using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GasSystem
{
    // xz rectangle expanded by the player capsule radius, then the unpolluted margin.
    private Vector4 refuge;
    private readonly Vector4[] leaks = new Vector4[3];
    private GasSource[] valves;
    private Material mist;
    private Mesh sheet;
    private GameObject surface;
    public float SpreadSeconds { get; private set; }
    public bool InMist { get; private set; }
    public float ClearMargin => Mathf.Max(0, 10f - SpreadSeconds * (requiredEquipmentLevel >= 4 ? .7f : requiredEquipmentLevel == 3 ? .5f : .32f));
    public bool HasSurface => sheet != null && sheet.vertexCount > 0;

    public void RestoreSpread(float seconds)
    {
        SpreadSeconds = Mathf.Max(0, seconds);
        RefreshFront();
    }

    private void Start()
    {
        var zone = FindAnyObjectByType<SafeZone>();
        var bounds = zone != null ? zone.GetComponent<Collider>().bounds :
            new Bounds(transform.position, new Vector3(30, 8, 30));
        refuge = new Vector4(bounds.center.x, bounds.center.z, bounds.extents.x + .3f, bounds.extents.z + .3f);
        valves = FindObjectsByType<GasSource>();

        var shader = Resources.Load<Shader>("MineMist");
        if (shader == null) { Debug.LogError("Missing MineMist shader"); return; }
        mist = new Material(shader);
        mist.SetVector("_Refuge", refuge);
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        foreach (var part in FindObjectsByType<Minable>())
            if (part.IsVoxelChunk && part.gameObject.scene == gameObject.scene)
                part.AppendMist(vertices, indices);

        // The low mist bridges newly dug holes. One shared draw for the whole mine.
        sheet = new Mesh { name = "Ground mist", indexFormat = IndexFormat.UInt32 };
        sheet.SetVertices(vertices);
        sheet.SetTriangles(indices, 0);
        surface = new GameObject("貼地毒霧", typeof(MeshFilter), typeof(MeshRenderer));
        surface.GetComponent<MeshFilter>().sharedMesh = sheet;
        var renderer = surface.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = mist;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        RefreshFront();
    }

    private void RefreshFront()
    {
        if (AllValvesSealed)
        {
            if (surface != null && surface.activeSelf) surface.SetActive(false);
            return;
        }
        if (valves == null) return;
        for (int i = 0; i < leaks.Length; i++)
        {
            if (i >= valves.Length || valves[i] == null || !valves[i].isActiveAndEnabled)
            {
                leaks[i] = new Vector4(0, 0, -1000, 0);
                continue;
            }
            var p = valves[i].transform.position;
            leaks[i] = new Vector4(p.x, p.z, Mathf.Min(15, 2 + SpreadSeconds * .45f), 0);
        }
        if (mist == null) return;
        mist.SetVectorArray("_Leaks", leaks);
        mist.SetFloat("_Margin", ClearMargin);
        mist.SetFloat("_Clock", SpreadSeconds);
    }

    public bool ContainsMist(Vector3 point)
    {
        if (AllValvesSealed) return false;
        float edge = Mathf.Max(Mathf.Abs(point.x - refuge.x) - refuge.z,
            Mathf.Abs(point.z - refuge.y) - refuge.w);
        if (edge <= 0) return false;
        if (edge >= ClearMargin) return true;
        foreach (var leak in leaks)
            if (leak.z > 0 && new Vector2(point.x - leak.x, point.z - leak.y).sqrMagnitude <= leak.z * leak.z)
                return true;
        return false;
    }

    private void OnDisable() { if (surface != null) surface.SetActive(false); }
    private void OnEnable() { if (surface != null && !AllValvesSealed) surface.SetActive(true); }
    private void OnDestroy()
    {
        if (surface != null) Destroy(surface);
        if (mist != null) Destroy(mist);
        if (sheet != null) Destroy(sheet);
    }
}
