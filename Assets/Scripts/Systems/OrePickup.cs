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

    // One extra block lets a player standing against a step reach over its lip.
    private const float StepReach = 1f;
    private const float VerticalReach = 4f;
    private static readonly RaycastHit[] hits = new RaycastHit[16];
    public bool Pulling { get; private set; }
    public bool Blocked { get; private set; }

    // Ignore the player's own capsule and other loose ore, including solid copper drops.
    private static bool Clear(Vector3 from, Vector3 to, Transform player)
    {
        var delta = to - from;
        float length = delta.magnitude;
        if (length < .001f) return true;
        int count = Physics.RaycastNonAlloc(from, delta / length, hits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var other = hits[i].collider;
            if (!other.transform.IsChildOf(player) && other.GetComponentInParent<OrePickup>() == null)
                return false;
        }
        return true;
    }

    private bool TryPull(Transform player, Vector3 target, out Vector3 next)
    {
        var from = transform.position;
        var offset = from - target;
        float horizontal = offset.x * offset.x + offset.z * offset.z;
        float reach = magnetRadius + StepReach;
        next = target;
        Blocked = false;
        if (horizontal > reach * reach || Mathf.Abs(offset.y) > VerticalReach) return false;

        // Keep the normal radius on open, level ground. A low ledge can stop
        // the player's feet even when the path to their chest is clear.
        if (!Pulling && horizontal > magnetRadius * magnetRadius &&
            Mathf.Abs(from.y - player.position.y) < .5f)
        {
            var knee = player.position + Vector3.up * .35f;
            if (Clear(knee, new Vector3(from.x, knee.y, from.z), player)) return false;
        }

        if (Clear(from, target, player)) return true;

        // Lift out of a shaft or cross the edge of a platform before descending.
        // Validate the entire route first so a solid wall cannot pull the ore away.
        float height = Mathf.Max(from.y, target.y + .6f);
        var lip = new Vector3(from.x, height, from.z);
        var abovePlayer = new Vector3(target.x, height, target.z);
        if (!Clear(from, lip, player) || !Clear(lip, abovePlayer, player) ||
            !Clear(abovePlayer, target, player))
        {
            Blocked = true;
            return false;
        }
        next = (lip - from).sqrMagnitude > .000001f ? lip : abovePlayer;
        return true;
    }

    private void Update()
    {
        if (collected || ore == null) return;
        var game = GameManager.Instance;
        if (game.State != GameState.Playing) return;

        // Restored drops spawn before BeginLevel. Once the tutorial is active,
        // resume tracking a loose item if no other pickup currently owns the marker.
        if (savedDrop != null && game.TrainingMine && game.CurrentLevel.gameObject.scene == gameObject.scene &&
            game.CurrentLevel.Visit is { } visit && visit.trainingDrop == null)
            visit.trainingDrop = this;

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
        Pulling = TryPull(player, target, out var next);
        if (!Pulling) return;

        if (next == target && (transform.position - target).sqrMagnitude <= collectRadius * collectRadius)
        {
            Collect();
            return;
        }

        if (TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
            body.isKinematic = true;
        transform.position = Vector3.MoveTowards(transform.position, next, magnetSpeed * Time.deltaTime);
        if (savedDrop != null) savedDrop.position = transform.position;
    }

    private void Collect()
    {
        collected = true;
        if (savedDrop != null) savedDrop.dropped = false;
        GameManager.Instance.CollectOre(ore, amount);
        Destroy(gameObject);
    }
}
