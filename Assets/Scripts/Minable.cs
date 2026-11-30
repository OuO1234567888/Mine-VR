using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Minable : MonoBehaviour
{
    [SerializeField] private int maxHealth = 5;
    [SerializeField] private GameObject mineParticlePrefab; // Mining Particle System
    [SerializeField] private GameObject dropPrefab;          // 掉落物，可不填
    [SerializeField] private Renderer crackRenderer;         // 不填會自動找名為 Crack 的子物件

    private int health;
    private MaterialPropertyBlock block;
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");

    void Awake()
    {
        health = maxHealth;
        block = new MaterialPropertyBlock();

        if (crackRenderer == null)
        {
            Transform crack = transform.Find("Crack");
            if (crack != null) crackRenderer = crack.GetComponent<Renderer>();
        }
        SetCrack(0f);
    }

    public void Hit(int damage, Vector3 hitPoint)
    {
        if (health <= 0) return;

        health -= damage;

        if (mineParticlePrefab != null)
        {
            GameObject fx = Instantiate(mineParticlePrefab, hitPoint, Quaternion.identity);
            Destroy(fx, 2f);
        }

        // 血量越少，裂紋擴散越大
        SetCrack(1f - (float)health / maxHealth);

        if (health <= 0) Break();
    }

    private void SetCrack(float progress)
    {
        if (crackRenderer == null) return;
        crackRenderer.GetPropertyBlock(block);
        block.SetFloat(ProgressId, progress);
        crackRenderer.SetPropertyBlock(block);
    }

    private void Break()
    {
        if (dropPrefab != null)
            Instantiate(dropPrefab, transform.position + Vector3.up * 0.6f, Quaternion.identity);

        Destroy(gameObject);
    }
}
