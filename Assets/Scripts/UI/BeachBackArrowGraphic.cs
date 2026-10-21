using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Resolution-independent curved back arrow matching the paper menu buttons.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BeachBackArrowGraphic : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        Vector2 center = r.center;
        float scale = Mathf.Min(r.width, r.height);
        Vector2 previous = center + new Vector2(-0.04f, -0.23f) * scale;
        for (int i = 1; i <= 12; i++)
        {
            float angle = Mathf.Lerp(-90f, 180f, i / 12f) * Mathf.Deg2Rad;
            Vector2 point = center + new Vector2(Mathf.Cos(angle) * 0.28f, Mathf.Sin(angle) * 0.23f) * scale;
            Segment(mesh, previous, point, scale * 0.12f);
            previous = point;
        }

        int start = mesh.currentVertCount;
        mesh.AddVert(center + new Vector2(-0.48f, 0.03f) * scale, color, Vector2.zero);
        mesh.AddVert(center + new Vector2(-0.16f, 0.23f) * scale, color, Vector2.zero);
        mesh.AddVert(center + new Vector2(-0.16f, -0.17f) * scale, color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
    }

    private void Segment(VertexHelper mesh, Vector2 a, Vector2 b, float width)
    {
        Vector2 normal = new Vector2(a.y - b.y, b.x - a.x).normalized * width * 0.5f;
        int start = mesh.currentVertCount;
        mesh.AddVert(a - normal, color, Vector2.zero);
        mesh.AddVert(a + normal, color, Vector2.zero);
        mesh.AddVert(b + normal, color, Vector2.zero);
        mesh.AddVert(b - normal, color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
