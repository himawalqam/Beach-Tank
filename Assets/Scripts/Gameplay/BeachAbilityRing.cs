using UnityEngine;

public sealed class BeachAbilityRing : MonoBehaviour
{
    private LineRenderer line;
    private Color color;
    private float radius, born;
    private const int Segments = 48;
    private readonly Vector3[] points = new Vector3[Segments + 1];
    public static void Create(Vector3 position, Color tint, float size)
    {
        BeachVfx.Play(size > 4f ? BeachVfx.Cue.Water : BeachVfx.Cue.Collect, position + Vector3.up * .35f);
        var go = new GameObject("TidalAbilityFX"); go.transform.position = position + Vector3.up * 0.15f;
        var effect = go.AddComponent<BeachAbilityRing>(); effect.color = tint; effect.radius = size; effect.born = Time.time;
        effect.line = go.AddComponent<LineRenderer>(); effect.line.useWorldSpace = false; effect.line.positionCount = Segments + 1;
        effect.line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow"); effect.line.widthMultiplier = 0.16f;
        effect.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; effect.line.receiveShadows = false;
    }
    private void Update()
    {
        float fraction = (Time.time - born) / 0.65f;
        if (fraction >= 1f) { Destroy(gameObject); return; }
        float size = Mathf.Lerp(0.25f, radius, fraction);
        for (int i = 0; i <= Segments; i++) { float angle = i * Mathf.PI * 2 / Segments; points[i] = new Vector3(Mathf.Sin(angle) * size, 0, Mathf.Cos(angle) * size); }
        line.SetPositions(points); Color tint = color; tint.a = 1f - fraction; line.startColor = line.endColor = tint;
    }
}
