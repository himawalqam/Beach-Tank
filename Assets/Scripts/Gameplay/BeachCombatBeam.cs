using System.Collections.Generic;
using UnityEngine;

/// <summary>Bounded shared-material lines. Gameplay owns damage/healing independently of line visibility.</summary>
public sealed class BeachCombatBeam : MonoBehaviour
{
    private static readonly List<BeachCombatBeam> pool = new List<BeachCombatBeam>(12);
    private LineRenderer line;
    private float until;
    public static void Pulse(Vector3 from, Vector3 to, Color color)
    {
        if (!Application.isPlaying) return;
        BeachCombatBeam beam = null;
        for (int i = pool.Count-1; i >= 0; i--) { if (pool[i] == null) pool.RemoveAt(i); else if (!pool[i].gameObject.activeSelf) beam = pool[i]; }
        if (beam == null && pool.Count < 12)
        {
            var go = new GameObject("CombatLink"); beam = go.AddComponent<BeachCombatBeam>(); beam.line = go.AddComponent<LineRenderer>();
            beam.line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow"); beam.line.positionCount = 2; beam.line.widthMultiplier = .09f;
            beam.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; beam.line.receiveShadows = false; pool.Add(beam);
        }
        if (beam == null) return;
        beam.gameObject.SetActive(true); beam.line.startColor = beam.line.endColor = color; beam.line.SetPosition(0,from); beam.line.SetPosition(1,to); beam.until = Time.time + .15f;
    }
    private void Update() { if (Time.time >= until) gameObject.SetActive(false); }
    private void OnDestroy() => pool.Remove(this);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetPool() => pool.Clear();
}
