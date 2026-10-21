using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bounded shared-material lines. Gameplay owns damage/healing independently of line visibility.
/// </summary>
public sealed class BeachCombatBeam : MonoBehaviour
{
    public const int ElectricCapacity = 64;
    private static readonly List<BeachCombatBeam> pool = new List<BeachCombatBeam>(12 + ElectricCapacity);
    private LineRenderer line;
    private float until;
    private float started;
    private float nextFlicker;
    private bool electric;
    private Vector3 from;
    private Vector3 to;
    private readonly Vector3[] arc = new Vector3[12];

    public static void Pulse(Vector3 from, Vector3 to, Color color)
    {
        if (!Application.isPlaying) return;
        ShowAt(from, to, color, false, Time.time);
    }

    public static void Electric(Vector3 from, Vector3 to)
    {
        if (Application.isPlaying)
        {
            ShowAt(from, to, new Color(0.55f, 1f, 1f), true, Time.time);
        }
    }

    private static void ShowAt(Vector3 from, Vector3 to, Color color, bool electric, float now)
    {
        BeachCombatBeam beam = null;
        BeachCombatBeam oldest = null;
        int count = 0;
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i);
                continue;
            }

            var item = pool[i];
            if (item.electric != electric) continue;
            count++;
            if (!item.gameObject.activeSelf || item.until <= now)
            {
                beam = item;
            }

            if (oldest == null || item.until < oldest.until)
            {
                oldest = item;
            }
        }

        if (beam == null && count < (electric ? ElectricCapacity : 12))
        {
            var go = new GameObject(electric ? "Electric discharge arc" : "CombatLink");
            beam = go.AddComponent<BeachCombatBeam>();
            beam.electric = electric;
            beam.line = go.AddComponent<LineRenderer>();
            beam.line.sharedMaterial = electric ? Resources.Load<Material>("BeachWeapons/ElectricArc") : Resources.Load<Material>("BeachAdventure/AbilityGlow");
            if (beam.line.sharedMaterial == null)
            {
                beam.line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            }

            beam.line.positionCount = electric ? 12 : 2;
            beam.line.useWorldSpace = true;
            beam.line.widthMultiplier = electric ? 0.12f : 0.09f;
            beam.line.numCapVertices = 2;
            beam.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.line.receiveShadows = false;
            pool.Add(beam);
        }

        if (beam == null && electric)
        {
            beam = oldest;
        }

        if (beam == null) return;
        beam.from = from;
        beam.to = to;
        beam.started = now;
        beam.until = now + (electric ? 0.24f : 0.15f);
        beam.nextFlicker = now;
        beam.gameObject.SetActive(true);
        beam.line.startColor = beam.line.endColor = color;
        if (electric)
        {
            beam.RefreshArc(now);
        }
        else
        {
            beam.line.SetPosition(0, from);
            beam.line.SetPosition(1, to);
        }
    }

    private void RefreshArc(float now)
    {
        Vector3 direction = to - from;
        var side = Vector3.Cross(direction.normalized, Vector3.up);
        if (side.sqrMagnitude < 0.01f)
        {
            side = Vector3.right;
        }

        side.Normalize();
        var up = Vector3.Cross(side, direction.normalized);
        float amplitude = Mathf.Min(0.35f, direction.magnitude * 0.06f);
        float phase = Mathf.Floor((now - started) * 35f);
        for (int i = 0; i < arc.Length; i++)
        {
            float t = i / (float)(arc.Length - 1);
            float edge = i == 0 || i == arc.Length - 1 ? 0f : 1f;
            arc[i] = Vector3.Lerp(from, to, t) + edge * amplitude * (side * Mathf.Sin(i * 7.3f + phase * 2.1f) + up * Mathf.Sin(i * 11.1f - phase));
        }

        line.SetPositions(arc);
        nextFlicker = now + 0.028f;
    }

    private void Update()
    {
        if (Time.time >= until)
        {
            gameObject.SetActive(false);
            return;
        }

        if (!electric) return;
        if (Time.time >= nextFlicker)
        {
            RefreshArc(Time.time);
        }

        float alpha = Mathf.Clamp01((until - Time.time) / 0.12f);
        line.startColor = line.endColor = new Color(0.55f, 1f, 1f, alpha);
    }

    private void OnDestroy() => pool.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool() => pool.Clear();
}
