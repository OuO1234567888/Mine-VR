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
        speed = (transform.position - lastPos).magnitude / Time.deltaTime;
        lastPos = transform.position;
    }

    void OnTriggerEnter(Collider other)
    {
        if (speed < minSwingSpeed) return;                  // 只有快速揮動才算挖
        if (Time.time - lastHitTime < hitCooldown) return;  // 避免一下重複計算

        Minable m = other.GetComponentInParent<Minable>();
        if (m == null) return;

        lastHitTime = Time.time;
        m.Hit(damage, transform.position);
    }
}
