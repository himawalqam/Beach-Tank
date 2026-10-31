using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A font-independent star seal, shared by chapter charts and the result card.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BeachStarGraphic : MaskableGraphic
{
    private bool filled;
    private bool paper;

    public void SetState(bool earned, bool onPaper)
    {
        if (filled == earned && paper == onPaper) return;
        filled = earned;
        paper = onPaper;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * 0.47f;
        Color edge = filled ? new Color32(174, 126, 47, 255) : paper ? new Color32(115, 145, 141, 255) : new Color32(111, 156, 162, 255);
        Color face = filled ? new Color32(255, 216, 128, 255) : paper ? new Color32(213, 228, 217, 255) : new Color32(27, 66, 78, 255);
        AddStar(mesh, rect.center + Vector2.down * radius * 0.065f, radius, edge * color);
        AddStar(mesh, rect.center + Vector2.up * radius * 0.015f, radius * 0.82f, face * color);
    }

    private static void AddStar(VertexHelper mesh, Vector2 center, float radius, Color tint)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(center, tint, Vector2.zero);
        for (int i = 0; i < 10; i++)
        {
            float angle = (90f - i * 36f) * Mathf.Deg2Rad;
            float length = radius * (i % 2 == 0 ? 1f : 0.46f);
            mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length, tint, Vector2.zero);
        }

        for (int i = 0; i < 10; i++)
        {
            mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 10);
        }
    }
}
