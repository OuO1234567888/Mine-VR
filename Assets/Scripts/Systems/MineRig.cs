using UnityEngine;
using UnityEngine.XR;

// The existing CharacterController remains the collision body and tracking origin.
public sealed class MineRig
{
    private readonly Transform root, view;
    private readonly CharacterController body;
    private readonly Transform left, right, tool;
    private readonly Material surface;
    private readonly RaycastHit[] hits = new RaycastHit[24];
    private Vector3 origin, previousTip;
    private bool calibrated, snapHeld, armed, previousValid;
    private int owner;
    private float nextImpact;

    public bool Holding => owner != 0;
    public Vector3 Tip => tool.TransformPoint(new Vector3(0, .55f, .19f));

    public MineRig(Transform player, Transform camera, CharacterController controller)
    {
        root = player;
        view = camera;
        body = controller;
        var lens = camera.GetComponent<Camera>();
        if (lens != null) lens.nearClipPlane = .05f;
        surface = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        left = Part(root, "Left glove", Vector3.zero, Vector3.one * .085f, new Color(.13f,.63f,.78f));
        right = Part(root, "Right glove", Vector3.zero, Vector3.one * .085f, new Color(.92f,.55f,.15f));
        tool = new GameObject("Hand pick").transform;
        tool.SetParent(root, false);
        Part(tool, "Handle", Vector3.up * .19f, new Vector3(.035f,.77f,.035f), new Color(.43f,.22f,.08f));
        Part(tool, "Wrap", Vector3.zero, new Vector3(.043f,.2f,.043f), new Color(.14f,.1f,.08f));
        Part(tool, "Steel", Vector3.up * .56f, new Vector3(.07f,.075f,.29f), new Color(.46f,.58f,.67f));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var edge = Part(tool, "Edge", new Vector3(0,.54f,.165f * sign), new Vector3(.05f,.05f,.12f),
                new Color(.28f,.84f,.86f));
            edge.localRotation = Quaternion.Euler(25 * sign, 0, 0);
        }
        ResetTracking();
    }

    private Transform Part(Transform parent, string name, Vector3 position, Vector3 size, Color color)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = surface;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(properties);
        return part.transform;
    }

    public void Dispose()
    {
        if (left != null) Object.Destroy(left.gameObject);
        if (right != null) Object.Destroy(right.gameObject);
        if (tool != null) Object.Destroy(tool.gameObject);
        Object.Destroy(surface);
    }

    public void ResetTracking()
    {
        calibrated = previousValid = armed = false;
        owner = 0;
        left.gameObject.SetActive(false);
        right.gameObject.SetActive(false);
        tool.gameObject.SetActive(false);
    }

    public void Track(Pose head, bool floor, MineXR.Hand a, MineXR.Hand b, bool playing)
    {
        if (!calibrated)
        {
            origin = head.position;
            origin.y = floor ? 0 : head.position.y - 1.65f;
            calibrated = true;
        }

        // Move room-scale displacement through the capsule, not through mine walls.
        Vector3 offset = head.position - origin;
        Vector3 planar = new Vector3(offset.x, 0, offset.z);
        if (playing && planar.sqrMagnitude > .000001f && body.enabled)
        {
            body.Move(root.rotation * planar);
            origin += planar;
        }
        view.SetLocalPositionAndRotation(Vector3.up * Mathf.Clamp(offset.y, .35f, 2.3f), head.rotation);
        left.gameObject.SetActive(a.tracked);
        right.gameObject.SetActive(b.tracked);
        left.SetLocalPositionAndRotation(a.pose.position - origin, a.tracked ? a.pose.rotation : Quaternion.identity);
        right.SetLocalPositionAndRotation(b.pose.position - origin, b.tracked ? b.pose.rotation : Quaternion.identity);
        bool gripL = playing && a.tracked && a.grip;
        bool gripR = playing && b.tracked && b.grip;
        int next = owner == 1 && gripL ? 1 : gripR ? 2 : gripL ? 1 : 0;
        if (next != owner) { previousValid = false; armed = true; }
        owner = next;
        tool.gameObject.SetActive(Holding);
        if (!Holding) return;
        var hand = owner == 1 ? left : right;
        tool.SetLocalPositionAndRotation(hand.localPosition, hand.localRotation * Quaternion.Euler(35,0,0));
    }

    public void Turn(float axis)
    {
        if (Mathf.Abs(axis) < .35f) snapHeld = false;
        if (snapHeld || Mathf.Abs(axis) < .72f) return;
        snapHeld = true;
        root.Rotate(0, Mathf.Sign(axis) * 30f, 0);
        previousValid = false;
    }

    public Minable Swing(float seconds, GameManager game, bool haptics)
    {
        if (!Holding || game.State != GameState.Playing) { previousValid = false; return null; }
        // Compare local samples so walking, snapping and teleporting cannot cause a strike.
        Vector3 tip = root.InverseTransformPoint(Tip);
        Vector3 from = previousTip;
        previousTip = tip;
        if (!previousValid) { previousValid = true; return null; }
        Vector3 delta = tip - from;
        float travel = delta.magnitude;
        if (seconds <= 0 || seconds > .12f || travel > .45f) return null;
        float speed = travel / seconds;
        if (speed < .55f) armed = true;
        if (!armed || speed < 1.2f || Time.time < nextImpact) return null;
        int count = Physics.SphereCastNonAlloc(root.TransformPoint(from), .045f,
            root.TransformDirection(delta.normalized), hits, travel, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        int best = -1;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(root)) continue;
            if (best < 0 || hits[i].distance < hits[best].distance) best = i;
        }
        if (best < 0) return null;
        RaycastHit hit = hits[best];
        var block = hit.collider.GetComponentInParent<Minable>();
        if (block == null) return null;
        armed = false;
        nextImpact = Time.time + .25f / game.MiningSpeed;
        block.Hit(game.MiningDamage, hit.point, hit.normal);
        if (haptics) MineXR.Pulse(owner == 1 ? XRNode.LeftHand : XRNode.RightHand);
        return block;
    }
}
