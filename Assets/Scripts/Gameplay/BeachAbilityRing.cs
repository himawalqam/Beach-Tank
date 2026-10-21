using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable ground shockwaves. Radius communicates the gameplay area; allocation is capped.
/// </summary>
public sealed class BeachAbilityRing : MonoBehaviour
{
    private static readonly List<BeachAbilityRing> pool = new List<BeachAbilityRing>(8);
    private LineRenderer line;
    private Color color;
    private float radius;
    private float born;
    private const int Segments = 32;
    private readonly Vector3[] points = new Vector3[Segments + 1];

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
            effect.line = go.AddComponent<LineRenderer>();
            effect.line.useWorldSpace = false;
            effect.line.positionCount = Segments + 1;
            effect.line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            effect.line.widthMultiplier = 0.16f;
            effect.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            effect.line.receiveShadows = false;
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
        effect.radius = size;
        effect.born = Time.time;
        effect.gameObject.SetActive(true);
        effect.Draw(0f);
    }

    private void Draw(float fraction)
    {
        float size = Mathf.Lerp(0.25f, radius, fraction);
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2 / Segments;
            points[i] = new Vector3(Mathf.Sin(angle) * size, 0, Mathf.Cos(angle) * size);
        }

        line.SetPositions(points);
        Color tint = color;
        tint.a = 1f - fraction;
        line.startColor = line.endColor = tint;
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
