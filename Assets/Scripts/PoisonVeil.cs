using UnityEngine;
using UnityEngine.UI;

// Vertex alpha forms a soft, elliptical vignette on the existing stereo-aware HUD canvas.
public sealed class PoisonVeil : MaskableGraphic
{
    private const int Cells = 24;
    private int density;

    public void SetExposure(float exposure)
    {
        int next = Mathf.RoundToInt(255f * Mathf.InverseLerp(0.50f, 1f, exposure));
        if (next == density) return;
        density = next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (density == 0) return;

        Rect rect = rectTransform.rect;
        float amount = density / 255f;
        float innerRadius = Mathf.Lerp(1.15f, -0.45f, amount);
        for (int y = 0; y <= Cells; y++)
        {
            for (int x = 0; x <= Cells; x++)
            {
                Vector2 uv = new Vector2((float)x / Cells, (float)y / Cells);
                float radius = (2f * uv - Vector2.one).magnitude;
                Color tint = color;
                tint.a *= amount * Mathf.SmoothStep(0f, 1f, (radius - innerRadius) / 0.45f);
                mesh.AddVert(Rect.NormalizedToPoint(rect, uv), tint, Vector2.zero);

                if (x == 0 || y == 0) continue;
                int topRight = y * (Cells + 1) + x;
                int bottomLeft = topRight - Cells - 2;
                mesh.AddTriangle(bottomLeft, topRight - 1, topRight);
                mesh.AddTriangle(bottomLeft, topRight, bottomLeft + 1);
            }
        }
    }
}
