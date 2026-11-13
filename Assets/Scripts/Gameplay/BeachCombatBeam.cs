using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bounded shared-material lines. Gameplay owns damage/healing independently of line visibility.
/// </summary>
public sealed class BeachCombatBeam : MonoBehaviour
{
    public const int ElectricCapacity = 64;
    private static readonly List<BeachCombatBeam> pool = new List<BeachCombatBeam>(32 + ElectricCapacity);
    private LineRenderer line;
    private LineRenderer mantle;
    private Color color;
    private float until;
    private float started;
    private float nextFlicker;
    private bool electric;
    private bool ricochet;
    private bool flying;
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

    public static BeachCombatBeam BeginRicochet(Vector3 from, Vector3 direction)
    {
        if (!Application.isPlaying) return null;
        return ShowAt(from, from + direction * 0.08f, new Color(0.18f, 1f, 0.86f), false, Time.time, true);
    }

    public void MoveRicochet(Vector3 origin, Vector3 position, Vector3 direction)
    {
        float length = Mathf.Min(2.3f, Vector3.Distance(origin, position));
        SetStraightLine(position - direction * length, position);
    }

    public void EndRicochet()
    {
        flying = false;
        until = Time.time + 0.08f;
    }

    private static BeachCombatBeam ShowAt(Vector3 from, Vector3 to, Color color, bool electric, float now, bool ricochet = false)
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
            if (item.electric != electric || item.ricochet != ricochet) continue;
            count++;
            if (!item.flying && (!item.gameObject.activeSelf || item.until <= now))
            {
                beam = item;
            }

            if (oldest == null || item.until < oldest.until)
            {
                oldest = item;
            }
        }

        if (beam == null && count < (electric ? ElectricCapacity : ricochet ? 20 : 12))
        {
            var go = new GameObject(electric ? "Electric discharge arc" : ricochet ? "Pulse ricochet tracer" : "CombatLink");
            beam = go.AddComponent<BeachCombatBeam>();
            beam.electric = electric;
            beam.ricochet = ricochet;
            beam.line = go.AddComponent<LineRenderer>();
            var glow = new GameObject("Discharge mantle");
            glow.transform.SetParent(go.transform, false);
            beam.mantle = glow.AddComponent<LineRenderer>();
            beam.ConfigureLine(beam.line, false);
            beam.ConfigureLine(beam.mantle, true);
            pool.Add(beam);
        }

        if (beam == null && electric)
        {
            beam = oldest;
        }

        if (beam == null) return null;
        beam.from = from;
        beam.to = to;
        beam.color = color;
        beam.started = now;
        beam.until = now + (electric ? 0.24f : 0.15f);
        beam.nextFlicker = now;
        beam.gameObject.SetActive(true);
        if (electric)
        {
            beam.RefreshArc(now);
        }
        else
        {
            beam.SetStraightLine(from, to);
        }

        beam.flying = ricochet;
        beam.Draw(now);
        return beam;
    }

    private void SetStraightLine(Vector3 start, Vector3 end)
    {
        line.SetPosition(0, start);
        line.SetPosition(1, end);
        mantle.SetPosition(0, start);
        mantle.SetPosition(1, end);
    }

    private void ConfigureLine(LineRenderer renderer, bool outer)
    {
        var material = electric && outer ? Resources.Load<Material>("BeachWeapons/ElectricArc") : null;
        renderer.sharedMaterial = material != null ? material : Resources.Load<Material>("BeachAdventure/AbilityGlow");
        renderer.positionCount = electric ? arc.Length : 2;
        renderer.useWorldSpace = true;
        renderer.numCapVertices = 2;
        renderer.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.18f), new Keyframe(0.12f, 1f), new Keyframe(0.82f, 0.8f), new Keyframe(1f, 0.08f)
        );
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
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
            float edge = i == 0 || i == arc.Length - 1 ? 0f : Mathf.Sin(t * Mathf.PI);
            arc[i] = Vector3.Lerp(from, to, t) + edge * amplitude * (side * Mathf.Sin(i * 7.3f + phase * 2.1f) + up * Mathf.Sin(i * 11.1f - phase));
        }

        line.SetPositions(arc);
        mantle.SetPositions(arc);
        nextFlicker = now + 0.028f;
    }

    private void Update()
    {
        if (!flying && Time.time >= until)
        {
            gameObject.SetActive(false);
            return;
        }

        if (electric && Time.time >= nextFlicker)
        {
            RefreshArc(Time.time);
        }

        Draw(Time.time);
    }

    private void Draw(float now)
    {
        float remaining = flying ? 1f : Mathf.Clamp01((until - now) / (electric ? 0.24f : ricochet ? 0.08f : 0.15f));
        Color core = Color.Lerp(color, Color.white, electric ? 0.78f : 0.5f);
        core.a = color.a * Mathf.Min(1f, remaining * 2f);
        line.startColor = line.endColor = core;
        line.widthMultiplier = (electric ? 0.05f : ricochet ? 0.075f : 0.045f) * Mathf.Lerp(0.45f, 1f, remaining);
        Color glow = color;
        glow.a *= remaining * 0.48f;
        mantle.startColor = mantle.endColor = glow;
        mantle.widthMultiplier = electric || ricochet ? 0.14f : 0.11f;
    }

    private void OnDestroy() => pool.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool() => pool.Clear();
}
