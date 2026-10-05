using UnityEngine;
using UnityEngine.UI;

/// <summary>A tiny television/play pictogram, with no emoji/font dependency.</summary>
public sealed class BeachVideoIcon : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear(); var r=GetPixelAdjustedRect();
        Quad(mesh,r,.06f,.18f,.94f,.24f); Quad(mesh,r,.06f,.78f,.94f,.84f);
        Quad(mesh,r,.06f,.18f,.12f,.84f); Quad(mesh,r,.88f,.18f,.94f,.84f);
        Quad(mesh,r,.36f,.06f,.64f,.12f);
        int start=mesh.currentVertCount;
        mesh.AddVert(Point(r,.40f,.34f),color,Vector2.zero);
        mesh.AddVert(Point(r,.40f,.68f),color,Vector2.zero);
        mesh.AddVert(Point(r,.71f,.51f),color,Vector2.zero);
        mesh.AddTriangle(start,start+1,start+2);
    }
    private Vector3 Point(Rect r,float x,float y) => new Vector3(r.xMin+r.width*x,r.yMin+r.height*y);
    private void Quad(VertexHelper mesh,Rect r,float x,float y,float x1,float y1)
    {
        int start=mesh.currentVertCount;
        mesh.AddVert(Point(r,x,y),color,Vector2.zero);mesh.AddVert(Point(r,x,y1),color,Vector2.zero);
        mesh.AddVert(Point(r,x1,y1),color,Vector2.zero);mesh.AddVert(Point(r,x1,y),color,Vector2.zero);
        mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
    }
}
