using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Subtle light-to-dark shading on existing UI geometry, without changing transforms.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachPanelDepth : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || vertices.currentVertCount == 0) return;
        var rect = ((RectTransform)transform).rect;
        UIVertex vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            float height = Mathf.InverseLerp(rect.yMin, rect.yMax, vertex.position.y);
            Color tint = vertex.color;
            float shade = Mathf.Lerp(0.72f, 1.18f, height);
            tint.r *= shade;
            tint.g *= shade;
            tint.b *= shade;
            vertex.color = tint;
            vertices.SetUIVertex(vertex, i);
        }
    }
}
