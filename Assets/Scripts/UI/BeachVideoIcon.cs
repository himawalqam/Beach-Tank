using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A tiny television/play pictogram, with no emoji/font dependency.
/// </summary>
public sealed class BeachVideoIcon : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var r = GetPixelAdjustedRect();
        Quad(mesh, r, 0.06f, 0.18f, 0.94f, 0.24f);
        Quad(mesh, r, 0.06f, 0.78f, 0.94f, 0.84f);
        Quad(mesh, r, 0.06f, 0.18f, 0.12f, 0.84f);
        Quad(mesh, r, 0.88f, 0.18f, 0.94f, 0.84f);
        Quad(mesh, r, 0.36f, 0.06f, 0.64f, 0.12f);
        int start = mesh.currentVertCount;
        mesh.AddVert(Point(r, 0.40f, 0.34f), color, Vector2.zero);
        mesh.AddVert(Point(r, 0.40f, 0.68f), color, Vector2.zero);
        mesh.AddVert(Point(r, 0.71f, 0.51f), color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
    }

    private Vector3 Point(Rect r, float x, float y) => new Vector3(r.xMin + r.width * x, r.yMin + r.height * y);

    private void Quad(VertexHelper mesh, Rect r, float x, float y, float x1, float y1)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(Point(r, x, y), color, Vector2.zero);
        mesh.AddVert(Point(r, x, y1), color, Vector2.zero);
        mesh.AddVert(Point(r, x1, y1), color, Vector2.zero);
        mesh.AddVert(Point(r, x1, y), color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
