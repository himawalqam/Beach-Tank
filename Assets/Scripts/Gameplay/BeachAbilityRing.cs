using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable ground shockwaves. Radius communicates the gameplay area; allocation is capped.
/// </summary>
public sealed class BeachAbilityRing : MonoBehaviour
{
    private static readonly List<BeachAbilityRing> pool = new List<BeachAbilityRing>(8);
    private LineRenderer line;
    private LineRenderer perimeter;
    private Color color;
    private float radius;
    private float born;
    private const int Segments = 48;
    private readonly Vector3[] points = new Vector3[Segments + 1];
    private readonly Vector3[] perimeterPoints = new Vector3[Segments + 1];

    public static void Create(Vector3 position, Color tint, float size)
    {
        if (!Application.isPlaying) return;
        BeachAbilityRing effect = null;
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i);
            }
            else if (!pool[i].gameObject.activeSelf)
            {
                effect = pool[i];
            }
        }

        if (effect == null && pool.Count < 8)
        {
            var go = new GameObject("GroundShockwave");
            effect = go.AddComponent<BeachAbilityRing>();
            effect.line = effect.NewLine(go);
            var edge = new GameObject("Ability footprint");
            edge.transform.SetParent(go.transform, false);
            effect.perimeter = effect.NewLine(edge);
            pool.Add(effect);
        }

        if (effect == null) return;
        UnityEngine.AI.NavMeshHit ground;
        if (UnityEngine.AI.NavMesh.SamplePosition(position, out ground, 5f, UnityEngine.AI.NavMesh.AllAreas))
        {
            position.y = ground.position.y;
        }

        effect.transform.position = position + Vector3.up * 0.15f;
        effect.color = tint;
        effect.radius = Mathf.Max(0.01f, size);
        effect.born = Time.time;
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            effect.perimeterPoints[i] = new Vector3(Mathf.Sin(angle) * effect.radius, 0f, Mathf.Cos(angle) * effect.radius);
        }

        effect.perimeter.SetPositions(effect.perimeterPoints);
        effect.gameObject.SetActive(true);
        effect.Draw(0f);
    }

    private LineRenderer NewLine(GameObject go)
    {
        var renderer = go.AddComponent<LineRenderer>();
        renderer.useWorldSpace = false;
        renderer.positionCount = Segments + 1;
        renderer.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private void Draw(float fraction)
    {
        float travel = 1f - Mathf.Pow(1f - Mathf.Clamp01(fraction / 0.78f), 3f);
        float size = Mathf.Lerp(Mathf.Min(0.25f, radius), radius, travel);
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2 / Segments;
            points[i] = new Vector3(Mathf.Sin(angle) * size, 0, Mathf.Cos(angle) * size);
        }

        line.SetPositions(points);
        Color tint = color;
        tint.a *= Mathf.Pow(1f - fraction, 1.3f);
        line.startColor = line.endColor = tint;
        line.widthMultiplier = Mathf.Lerp(0.18f, 0.035f, fraction);
        // Keep the real reach visible from the impact frame while the pressure front expands.
        tint = color;
        tint.a *= 0.36f * Mathf.Clamp01((1f - fraction) / 0.45f);
        perimeter.startColor = perimeter.endColor = tint;
        perimeter.widthMultiplier = 0.035f;
    }

    private void Update()
    {
        float fraction = (Time.time - born) / 0.65f;
        if (fraction >= 1f)
        {
            gameObject.SetActive(false);
            return;
        }

        Draw(fraction);
    }

    private void OnDestroy() => pool.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool() => pool.Clear();
}
