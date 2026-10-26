using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Solid Figma surfaces with explicit corner and stroke dimensions.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BeachDossierDecoration : MaskableGraphic
{
    private float radius;
    private float stroke;
    private Color strokeColor;

    public void Configure(Color fill, float cornerRadius, float border, Color borderColor)
    {
        color = fill;
        radius = cornerRadius;
        stroke = border;
        strokeColor = borderColor;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        if (stroke > 0f)
        {
            Rounded(mesh, rect, radius, strokeColor);
            rect = new Rect(rect.x + stroke, rect.y + stroke, rect.width - stroke * 2f, rect.height - stroke * 2f);
        }

        Rounded(mesh, rect, Mathf.Max(0f, radius - stroke), color);
    }

    private static void Rounded(VertexHelper mesh, Rect rect, float radius, Color color)
    {
        radius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
        int centerIndex = mesh.currentVertCount;
        mesh.AddVert(rect.center, color, Vector2.zero);
        for (int i = 0; i < 64; i++)
        {
            int corner = i / 16;
            float angle = (270f + corner * 90f + i % 16 * 90f / 15f) * Mathf.Deg2Rad;
            Vector2 center = new Vector2(corner < 2 ? rect.xMax - radius : rect.xMin + radius,
                corner == 1 || corner == 2 ? rect.yMax - radius : rect.yMin + radius);
            mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
        }

        for (int i = 0; i < 64; i++)
        {
            mesh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 1 + (i + 1) % 64);
        }
    }
}
