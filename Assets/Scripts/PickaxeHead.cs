using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PickaxeHead : MonoBehaviour
{
    [SerializeField] private float minSwingSpeed = 1.2f; // 公尺/秒
    [SerializeField] private int damage = 1;
    [SerializeField] private float hitCooldown = 0.25f;

    private Vector3 lastPos;
    private float speed;
    private float lastHitTime = -999f;

    void Start() => lastPos = transform.position;

    void Update()
    {
        speed = Time.deltaTime > 0f ? (transform.position - lastPos).magnitude / Time.deltaTime : 0f;
        lastPos = transform.position;
    }

    void OnTriggerEnter(Collider other)
    {
        TryHit(other.GetComponentInParent<Minable>(), other.ClosestPoint(transform.position));
    }

    void OnTriggerStay(Collider other)
    {
        Minable minable = other.GetComponentInParent<Minable>();
        if (minable != null && minable.IsVoxelChunk)
            TryHit(minable, other.ClosestPoint(transform.position));
    }

    void TryHit(Minable minable, Vector3 hitPoint)
    {
        if (speed < minSwingSpeed) return;                  // 只有快速揮動才算挖
        if (minable == null) return;
        var manager = GameManager.Instance;
        if (manager.State != GameState.Playing || Time.time - lastHitTime < hitCooldown / manager.MiningSpeed)
            return;

        lastHitTime = Time.time;
        minable.Hit(damage * manager.MiningDamage, hitPoint);
    }
}
