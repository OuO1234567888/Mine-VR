using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Collider))]
public partial class Minable : MonoBehaviour
{
    private static AudioClip strikeSound;
    private static readonly AudioSource[] voices = new AudioSource[6];
    private static int nextVoice;

    private static void PlayAt(AudioClip clip, Vector3 position, float pitch)
    {
        if (clip == null || !Application.isPlaying) return;
        int slot = nextVoice++ % voices.Length;
        var source = voices[slot];
        if (!source)
        {
            source = voices[slot] = new GameObject("採掘音效").AddComponent<AudioSource>();
            source.spatialBlend = 1;
            source.playOnAwake = false;
        }
        source.transform.position = position;
        source.clip = clip;
        source.pitch = pitch;
        source.Play();
    }
    private static AudioClip breakSound;

    private static void PlayBreakSound(Vector3 position)
    {
        if (breakSound == null)
            breakSound = Resources.Load<AudioClip>("RockBreak");
        if (breakSound != null)
            PlayAt(breakSound, position, .95f);
    }
    private const float MiningIdleTimeout = 0.5f;

    [SerializeField] private int maxHealth = 5;
    [SerializeField] private GameObject mineParticlePrefab;
    [SerializeField] private GameObject breakParticlePrefab;
    [SerializeField] private GameObject dropPrefab;
    [SerializeField] private Renderer crackRenderer;
    [SerializeField] private bool voxelChunkMode;
    [SerializeField] private List<Vector3Int> voxelPositions =
        new List<Vector3Int>();
    [SerializeField] private float voxelSize = 1f;
    [SerializeField] private Vector3 voxelScale = Vector3.one;
    [SerializeField] private Mesh voxelSourceMesh;
    [SerializeField] private Material[] voxelMaterials;
    [SerializeField] private Mesh voxelCrackMesh;
    [SerializeField] private Material voxelCrackMaterial;
    [SerializeField] private Quaternion mineParticleRotation =
        Quaternion.identity;

    private int health;
    private MaterialPropertyBlock block;
    private HashSet<Vector3Int> remainingVoxels;
    private Dictionary<Vector3Int, int> voxelHealth;
    private Dictionary<Vector3Int, GameObject> voxelCracks;
    private Mesh runtimeGeneratedMesh;
    private MeshFilter voxelMeshFilter;
    private MeshRenderer voxelMeshRenderer;
    private MeshCollider voxelMeshCollider;
    private GameObject activeMiningEffect;
    private ParticleSystem[] activeMiningSystems;
    private Vector3Int activeCrackVoxel;
    private bool hasActiveCrackVoxel;

    private static readonly int ProgressId =
        Shader.PropertyToID("_Progress");

    public float MiningProgress
    {
        get
        {
            int remaining = health;
            if (voxelChunkMode && (!hasActiveCrackVoxel || !voxelHealth.TryGetValue(activeCrackVoxel, out remaining)))
                return 0f;
            return Mathf.Clamp01(1f - (float)remaining / maxHealth);
        }
    }

    public bool IsVoxelChunk
    {
        get { return voxelChunkMode; }
    }

    void Awake()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        block = new MaterialPropertyBlock();

        if (voxelChunkMode)
        {
            InitializeVoxelState();
            return;
        }

        health = maxHealth;
        ResolveCrackRenderer();
        SetCrack(0f);
    }

    void OnDestroy()
    {
        CancelInvoke(nameof(StopMining));
        StopMiningEffect();
        if (Application.isPlaying && runtimeGeneratedMesh != null)
            Destroy(runtimeGeneratedMesh);
    }

    public void ConfigureMiningEffects(
        GameObject particlePrefab,
        Quaternion particleRotation)
    {
        if (particlePrefab != null)
            mineParticlePrefab = particlePrefab;

        mineParticleRotation = particleRotation;
        ResolveCrackRenderer();
        if (!voxelChunkMode)
            SetCrack(0f);
    }

    public Mesh ConfigureVoxelChunk(
        Vector3Int[] positions,
        float blockSize,
        Vector3 blockScale,
        Mesh sourceMesh,
        Material[] materials,
        Mesh crackMesh,
        Material crackMaterial,
        GameObject particlePrefab,
        Quaternion particleRotation)
    {
        if (positions == null || sourceMesh == null ||
            materials == null || materials.Length != 1 ||
            sourceMesh.subMeshCount != 1)
        {
            throw new ArgumentException(
                "Voxel chunks require positions and a single-submesh stone mesh.");
        }

        voxelChunkMode = true;
        voxelPositions = new List<Vector3Int>(positions);
        voxelSize = Mathf.Max(0.01f, blockSize);
        voxelScale = blockScale;
        voxelSourceMesh = sourceMesh;
        voxelMaterials = materials;
        voxelCrackMesh = crackMesh;
        voxelCrackMaterial = crackMaterial;
        mineParticlePrefab = particlePrefab;
        mineParticleRotation = particleRotation;

        voxelMeshFilter = GetComponent<MeshFilter>();
        voxelMeshRenderer = GetComponent<MeshRenderer>();
        voxelMeshCollider = GetComponent<MeshCollider>();
        if (voxelMeshFilter == null || voxelMeshRenderer == null ||
            voxelMeshCollider == null)
        {
            throw new InvalidOperationException(
                "Voxel chunk requires MeshFilter, MeshRenderer, and MeshCollider components.");
        }

        voxelMeshRenderer.sharedMaterials = voxelMaterials;
        InitializeVoxelState();
        RebuildVoxelMesh();
        return voxelMeshFilter.sharedMesh;
    }

    public void Hit(int damage, Vector3 hitPoint)
    {
        Hit(damage, hitPoint, Vector3.zero);
    }

    public void Hit(int damage, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (voxelChunkMode)
        {
            HitVoxel(damage, hitPoint, hitNormal);
            return;
        }

        if (health <= 0)
            return;

        ScheduleMiningStop();
        health -= damage;
        if (visit != null) visit.RecordOre(oreIndex, health);
        PlayMiningEffect(hitPoint);
        SetCrack(1f - (float)health / maxHealth);

        if (health <= 0)
            Break();
    }

    public void StopMining()
    {
        CancelInvoke(nameof(StopMining));
        if (voxelChunkMode)
        {
            if (hasActiveCrackVoxel)
                SetVoxelCrack(activeCrackVoxel, 0f);

            hasActiveCrackVoxel = false;
        }
        else
        {
            SetCrack(0f);
        }

        StopMiningEffect();
    }

    private bool ResolveVoxel(Vector3 hitPoint, Vector3 hitNormal, out Vector3Int voxel)
    {
        voxel = default;
        if (remainingVoxels == null || remainingVoxels.Count == 0)
            return false;

        Vector3 pointInsideVoxel = hitNormal.sqrMagnitude > 0f
            ? hitPoint - hitNormal * (voxelSize * 0.02f)
            : hitPoint;
        Vector3 localGridPosition =
            transform.InverseTransformPoint(pointInsideVoxel) / voxelSize;
        return TryFindNearestVoxel(localGridPosition, out voxel);
    }

    // Resolve the same cell as HitVoxel, including a hit on the side of a shaft.
    public bool TryMiningCenter(Vector3 hitPoint, Vector3 hitNormal, out Vector3 center, out float progress)
    {
        center = default;
        progress = 0;
        if (!isActiveAndEnabled) return false;
        if (!voxelChunkMode)
        {
            center = transform.position;
            progress = MiningProgress;
            return health > 0;
        }
        if (!ResolveVoxel(hitPoint, hitNormal, out var voxel)) return false;
        center = CenterOf(voxel);
        // StopMining hides the cracks but keeps the actual damage on this cell.
        if (voxelHealth.TryGetValue(voxel, out int hp))
            progress = Mathf.Clamp01(1f - (float)hp / maxHealth);
        return true;
    }

    public bool MatchesScan(Vector3 hitPoint, Vector3 hitNormal, Vector3 target) =>
        TryMiningCenter(hitPoint, hitNormal, out var center, out _) && (center - target).sqrMagnitude < .0001f;

    private void HitVoxel(int damage, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (!ResolveVoxel(hitPoint, hitNormal, out var voxel))
            return;

        ScheduleMiningStop();
        if (hasActiveCrackVoxel && activeCrackVoxel != voxel)
            SetVoxelCrack(activeCrackVoxel, 0f);

        activeCrackVoxel = voxel;
        hasActiveCrackVoxel = true;
        // Intact cells use maxHealth implicitly. Only damaged stone needs an entry.
        if (!voxelHealth.TryGetValue(voxel, out int currentHealth))
            currentHealth = maxHealth;
        currentHealth -= damage;
        voxelHealth[voxel] = currentHealth;
        visit?.RecordStone(voxel, currentHealth);

        PlayMiningEffect(hitPoint);
        SetVoxelCrack(
            voxel, Mathf.Clamp01(1f - (float)currentHealth / maxHealth));

        if (currentHealth <= 0)
            BreakVoxel(voxel);
    }

    private bool TryFindNearestVoxel(
        Vector3 localGridPosition,
        out Vector3Int nearest)
    {
        Vector3Int direct = new Vector3Int(
            Mathf.FloorToInt(localGridPosition.x),
            Mathf.FloorToInt(localGridPosition.y),
            Mathf.FloorToInt(localGridPosition.z));
        if (remainingVoxels.Contains(direct))
        {
            nearest = direct;
            return true;
        }

        nearest = default(Vector3Int);
        float nearestDistance = float.MaxValue;
        foreach (Vector3Int voxel in remainingVoxels)
        {
            Vector3 center = (Vector3)voxel + Vector3.one * 0.5f;
            float distance = (center - localGridPosition).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearest = voxel;
                nearestDistance = distance;
            }
        }

        return nearestDistance <= 1f;
    }

    private void BreakVoxel(Vector3Int voxel)
    {
        CancelInvoke(nameof(StopMining));
        if (visit != null && buried.TryGetValue(voxel + 2 * Vector3Int.down, out var deeper))
            visit.Trace(CenterOf(voxel + Vector3Int.down), deeper.Mineral);
        Reveal(voxel);
        remainingVoxels.Remove(voxel);
        voxelHealth.Remove(voxel);
        if (hasActiveCrackVoxel && activeCrackVoxel == voxel)
            hasActiveCrackVoxel = false;
        StopMiningEffect();

        Vector3 localBreakPosition = ((Vector3)voxel + Vector3.one * 0.5f) * voxelSize;
        Vector3 breakPosition = transform.TransformPoint(localBreakPosition);
        PlayBreakSound(breakPosition);
        if (breakParticlePrefab != null)
        {
            Instantiate(
                breakParticlePrefab,
                breakPosition,
                Quaternion.identity);
        }

        GameObject crack;
        if (voxelCracks.TryGetValue(voxel, out crack))
        {
            voxelCracks.Remove(voxel);
            Destroy(crack);
        }

        if (dropPrefab != null)
        {
            Vector3 localDropPosition =
                ((Vector3)voxel + new Vector3(0.5f, 1.1f, 0.5f)) *
                voxelSize;
            Instantiate(
                dropPrefab,
                transform.TransformPoint(localDropPosition),
                Quaternion.identity);
        }

        RebuildVoxelMesh();
    }

    private void ScheduleMiningStop()
    {
        CancelInvoke(nameof(StopMining));
        Invoke(nameof(StopMining), MiningIdleTimeout);
    }

    private void InitializeVoxelState()
    {
        remainingVoxels = new HashSet<Vector3Int>(voxelPositions);
        voxelHealth = new Dictionary<Vector3Int, int>();
        voxelCracks = new Dictionary<Vector3Int, GameObject>();

        if (voxelMeshFilter == null)
            voxelMeshFilter = GetComponent<MeshFilter>();
        if (voxelMeshRenderer == null)
            voxelMeshRenderer = GetComponent<MeshRenderer>();
        if (voxelMeshCollider == null)
            voxelMeshCollider = GetComponent<MeshCollider>();
    }

    private void RebuildVoxelMesh()
    {
        if (voxelMeshFilter == null || voxelMeshCollider == null ||
            voxelSourceMesh == null)
            return;

        if (remainingVoxels.Count == 0)
        {
            voxelMeshCollider.sharedMesh = null;
            voxelMeshFilter.sharedMesh = null;
            voxelMeshCollider.enabled = false;
            voxelMeshRenderer.enabled = false;
            return;
        }

        CombineInstance[] combines =
            new CombineInstance[remainingVoxels.Count];
        int index = 0;
        foreach (Vector3Int voxel in remainingVoxels)
        {
            combines[index].mesh = voxelSourceMesh;
            combines[index].subMeshIndex = 0;
            combines[index].transform = Matrix4x4.TRS(
                ((Vector3)voxel + Vector3.one * 0.5f) * voxelSize,
                Quaternion.identity,
                voxelScale);
            index++;
        }

        // Detach before modifying physics geometry. Never clear the authored asset.
        voxelMeshCollider.sharedMesh = null;
        Mesh mesh = Application.isPlaying ? runtimeGeneratedMesh : null;
        if (mesh == null)
        {
            mesh = new Mesh { name = "MineableStoneChunk", indexFormat = IndexFormat.UInt32 };
            if (Application.isPlaying) runtimeGeneratedMesh = mesh;
        }
        else
        {
            mesh.Clear();
        }
        mesh.CombineMeshes(combines, true, true);
        voxelMeshFilter.sharedMesh = mesh;
        voxelMeshCollider.sharedMesh = mesh;
        voxelMeshRenderer.enabled = true;
        voxelMeshCollider.enabled = true;
    }

    private void SetVoxelCrack(Vector3Int voxel, float progress)
    {
        if (voxelCrackMesh == null || voxelCrackMaterial == null)
            return;

        GameObject crack;
        if (!voxelCracks.TryGetValue(voxel, out crack))
        {
            if (progress <= 0f)
                return;

            crack = new GameObject("Crack");
            crack.transform.SetParent(transform, false);
            crack.transform.localPosition =
                ((Vector3)voxel + Vector3.one * 0.5f) * voxelSize;
            crack.transform.localRotation = Quaternion.identity;
            crack.transform.localScale = voxelScale * 1.001f;

            MeshFilter filter = crack.AddComponent<MeshFilter>();
            filter.sharedMesh = voxelCrackMesh;
            MeshRenderer renderer = crack.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = voxelCrackMaterial;
            voxelCracks.Add(voxel, crack);
        }

        Renderer crackRenderer = crack.GetComponent<Renderer>();
        crackRenderer.enabled = progress > 0f;
        crackRenderer.GetPropertyBlock(block);
        block.SetFloat(ProgressId, progress);
        crackRenderer.SetPropertyBlock(block);
    }

    private void PlayMiningEffect(Vector3 hitPoint)
    {
        if (strikeSound == null)
            strikeSound = Resources.Load<AudioClip>("MineVRPickStrike");
        if (strikeSound != null)
            PlayAt(strikeSound, hitPoint, Mineral == null ? .94f : 1.14f);

        if (mineParticlePrefab == null)
            return;

        if (activeMiningEffect == null)
        {
            activeMiningEffect = Instantiate(
                mineParticlePrefab, hitPoint, mineParticleRotation);
            activeMiningSystems =
                activeMiningEffect.GetComponentsInChildren<ParticleSystem>(true);
        }
        else
        {
            activeMiningEffect.transform.SetPositionAndRotation(
                hitPoint, mineParticleRotation);
        }

        foreach (ParticleSystem system in activeMiningSystems)
        {
            if (!system.isPlaying)
                system.Play(true);
        }
    }

    private void StopMiningEffect()
    {
        if (activeMiningEffect == null)
            return;

        foreach (ParticleSystem system in activeMiningSystems)
        {
            if (system != null)
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        Destroy(activeMiningEffect);
        activeMiningEffect = null;
        activeMiningSystems = null;
    }

    private void ResolveCrackRenderer()
    {
        if (crackRenderer != null)
            return;

        Transform crack = transform.Find("Crack");
        if (crack != null)
            crackRenderer = crack.GetComponent<Renderer>();
    }

    private void SetCrack(float progress)
    {
        if (crackRenderer == null)
            return;

        if (block == null)
            block = new MaterialPropertyBlock();

        crackRenderer.enabled = progress > 0f;
        crackRenderer.GetPropertyBlock(block);
        block.SetFloat(ProgressId, progress);
        crackRenderer.SetPropertyBlock(block);
    }

    private void Break()
    {
        StopMining();
        UnregisterDeposit();
        visit?.Trace(transform.position, Mineral);
        PlayBreakSound(transform.position);
        if (breakParticlePrefab != null)
            Instantiate(breakParticlePrefab, transform.position, Quaternion.identity);
        if (dropPrefab != null)
            SpawnDrop(transform.position + Vector3.up * 0.6f);

        Destroy(gameObject);
    }
}
