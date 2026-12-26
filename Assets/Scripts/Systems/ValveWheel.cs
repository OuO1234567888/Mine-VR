using System.Collections.Generic;
using UnityEngine;

// Use the original valve post mesh. One combined wheel, with no extra colliders.
public sealed class ValveWheel : MonoBehaviour
{
    private Mesh wheel;
    private Material paint;

    public static void Attach(MeshFilter post, Transform valve)
    {
        var model = new GameObject("橘色關閉手輪", typeof(MeshFilter), typeof(MeshRenderer));
        model.transform.SetParent(valve, false);
        var toEntrance = Vector3.ProjectOnPlane(valve.parent.position - valve.position, Vector3.up);
        if (toEntrance.sqrMagnitude > .01f)
            model.transform.rotation = Quaternion.LookRotation(toEntrance, Vector3.up);
        model.AddComponent<ValveWheel>().Build(post);
    }

    private void Build(MeshFilter post)
    {
        var pieces = new List<CombineInstance>();
        void Rod(Vector3 a, Vector3 b, float radius)
        {
            var delta = b - a;
            pieces.Add(new CombineInstance
            {
                mesh = post.sharedMesh,
                transform = Matrix4x4.TRS((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, delta),
                    new Vector3(radius * 2, delta.magnitude * .5f, radius * 2))
            });
        }

        Vector3 hub = new Vector3(0, 1.54f, .60f);
        Vector3 Rim(int i)
        {
            float angle = i * Mathf.PI / 12;
            return hub + .49f * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
        }
        for (int i = 0; i < 24; i++)
        {
            var tangent = (Rim(i + 1) - Rim(i)).normalized * .011f;
            Rod(Rim(i) - tangent, Rim(i + 1) + tangent, .066f);
            if (i % 4 == 0) Rod(hub, Rim(i), .037f);
        }
        Rod(hub - .26f * Vector3.forward, hub + .09f * Vector3.forward, .105f);
        Rod(Vector3.up * .20f, Vector3.up * .35f, .52f);
        Rod(Vector3.up * 1.88f, Vector3.up * 2.01f, .52f);

        wheel = new Mesh { name = "Valve handwheel" };
        wheel.CombineMeshes(pieces.ToArray());
        GetComponent<MeshFilter>().sharedMesh = wheel;
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        paint = unlit != null ? new Material(unlit) : new Material(post.GetComponent<Renderer>().sharedMaterial);
        paint.SetColor("_BaseColor", new Color(1f, .42f, .055f));
        GetComponent<MeshRenderer>().sharedMaterial = paint;
    }

    private void OnDestroy()
    {
        if (wheel != null) Destroy(wheel);
        if (paint != null) Destroy(paint);
    }
}