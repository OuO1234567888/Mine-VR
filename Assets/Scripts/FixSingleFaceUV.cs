using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class FixSingleFaceUV : MonoBehaviour
{
    // 目標面的法線方向（例如：Vector3.up 為上面、Vector3.forward 為前面、Vector3.right 為右面）
    [SerializeField] private Vector3 targetFaceNormal = Vector3.up;
    // 旋轉角度（0、90、180、270）或是否水平/垂直鏡像
    [SerializeField] private float rotateDegrees = 180f;
    [SerializeField] private bool flipU = false;
    [SerializeField] private bool flipV = false;

    private void Awake()
    {
        ApplyFaceUVFix();
    }

    public void ApplyFaceUVFix()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        // 複製一份 Mesh，避免改到共用資源或原始 Asset
        Mesh mesh = Instantiate(mf.sharedMesh);
        mf.mesh = mesh;

        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector2[] uvs = mesh.uv;

        List<int> faceIndices = new List<int>(4);
        Vector3 desiredNormal = targetFaceNormal.normalized;

        // 找出法線最接近目標方向的 4 個頂點
        for (int i = 0; i < normals.Length; i++)
        {
            if (Vector3.Dot(normals[i].normalized, desiredNormal) > 0.99f)
            {
                faceIndices.Add(i);
            }
        }

        if (faceIndices.Count == 0) return;

        // 計算該面 UV 的中心點，以中心點進行旋轉與鏡像
        Vector2 center = Vector2.zero;
        foreach (int idx in faceIndices)
        {
            center += uvs[idx];
        }
        center /= faceIndices.Count;

        float rad = rotateDegrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);

        foreach (int idx in faceIndices)
        {
            Vector2 p = uvs[idx] - center;

            if (flipU) p.x = -p.x;
            if (flipV) p.y = -p.y;

            Vector2 rotated = new Vector2(
                p.x * cos - p.y * sin,
                p.x * sin + p.y * cos
            );

            uvs[idx] = rotated + center;
        }

        mesh.uv = uvs;
        mesh.RecalculateBounds();
    }
}