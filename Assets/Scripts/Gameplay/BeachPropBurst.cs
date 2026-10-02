using UnityEngine;

/// <summary>Short lived world feedback; dimensions change without touching any UI.</summary>
public sealed class BeachPropBurst : MonoBehaviour
{
    private LineRenderer line;
    private Material material;
    private float startedAt;
    private Vector3 center;
    private bool ring;
    public static void Show(Vector3 start, Vector3 end, bool explosion, Transform parent = null)
    {
        BeachVfx.Play(BeachVfx.Cue.Blast, explosion ? start + Vector3.up * .4f : end);
        if (explosion) return;
        var go = new GameObject(explosion ? "PowderBlast" : "CannonTracer");
        if (parent != null) go.transform.SetParent(parent, false);
        var burst = go.AddComponent<BeachPropBurst>(); burst.center = start; burst.ring = explosion; burst.startedAt = Time.time;
        burst.line = go.AddComponent<LineRenderer>(); burst.line.useWorldSpace = true; burst.line.loop = explosion;
        burst.line.positionCount = explosion ? 40 : 2; burst.line.widthMultiplier = explosion ? 0.24f : 0.14f;
        burst.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; burst.line.receiveShadows = false;
        burst.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        burst.material.SetColor("_BaseColor", explosion ? new Color(1f, 0.48f, 0.12f) : new Color(1f, 0.85f, 0.35f));
        burst.line.sharedMaterial = burst.material;
        if (!explosion) { burst.line.SetPosition(0, start); burst.line.SetPosition(1, end); }
    }
    private void Update()
    {
        float progress = (Time.time - startedAt) / 0.4f;
        if (progress >= 1f) { Destroy(gameObject); return; }
        line.widthMultiplier = Mathf.Lerp(ring ? 0.3f : 0.14f, 0.01f, progress);
        if (!ring) return;
        for (int i = 0; i < 40; i++)
        {
            float angle = i * Mathf.PI * 2f / 40f;
            line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0.1f, Mathf.Sin(angle)) * Mathf.Lerp(0.4f, 6f, progress));
        }
    }
    private void OnDestroy() { if (material != null) Destroy(material); }
}
