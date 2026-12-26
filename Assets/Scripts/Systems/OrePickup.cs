using UnityEngine;

/// <summary>
/// 掉落的礦物。掛在 Minable 的 Drop Prefab 上，並指定這顆是哪種礦（OreData）。
/// 玩家靠近會被吸過來並自動撿起，不需要額外設定 Collider。
/// </summary>
public class OrePickup : MonoBehaviour
{
    [SerializeField] private OreData ore;
    [SerializeField] private int amount = 1;
    [SerializeField] private float magnetRadius = 2.5f;
    [SerializeField] private float collectRadius = 0.8f;
    [SerializeField] private float magnetSpeed = 6f;
    [Tooltip("剛掉出來的這段時間不會被撿起，避免挖到瞬間就消失")]
    [SerializeField] private float pickupDelay = 0.4f;
    [Tooltip("多久沒撿就消失，0 代表永遠不消失")]
    [SerializeField] private float lifetime = 0f;
    [Tooltip("以玩家腳下往上多高的位置為撿取中心（VR 站姿大約手胸高度）")]
    [SerializeField] private float targetHeight = 1.0f;

    private Minable.OreEdit savedDrop;
    public void Track(Minable.OreEdit edit) => savedDrop = edit;
    private void OnDestroy()
    {
        if (savedDrop != null) savedDrop.dropped = false;
    }

    public OreData Ore => ore;
    private float spawnTime;
    private bool collected;

    private void Start()
    {
        spawnTime = Time.time;
        if (ore == null)
            Debug.LogWarning("OrePickup 沒有指定 Ore（OreData），這顆礦不會被撿起：" + name, this);
    }

    private void Update()
    {
        if (collected || ore == null)
            return;

        if (lifetime > 0f && Time.time - spawnTime >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (Time.time - spawnTime < pickupDelay)
            return;

        Transform player = PlayerUtil.GetPlayer();
        if (player == null)
            return;

        Vector3 target = player.position + Vector3.up * targetHeight;
        float distance = Vector3.Distance(transform.position, target);

        if (distance <= collectRadius)
        {
            Collect();
            return;
        }

        // Pull a drop up a narrow shaft without requiring a three-block jump back out.
        Vector3 offset = target - transform.position;
        bool aboveShaft = offset.y > 0 && offset.y <= 4f &&
            offset.x * offset.x + offset.z * offset.z <= 1.5f * 1.5f;
        if (distance <= magnetRadius || aboveShaft)
        {
            Rigidbody body = GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
                body.isKinematic = true;

            transform.position = Vector3.MoveTowards(
                transform.position, target, magnetSpeed * Time.deltaTime);
            if (savedDrop != null) savedDrop.position = transform.position;
        }
    }

    private void Collect()
    {
        collected = true;
        if (savedDrop != null) savedDrop.dropped = false;
        GameManager.Instance.CollectOre(ore, amount);
        Destroy(gameObject);
    }
}
