using UnityEngine;

/// <summary>Opt-in mission damage receiver: beams affect only explicitly authored capacitors.</summary>
public sealed class BeachOperationTarget : MonoBehaviour, IDamageable
{
    private BeachChapterMission mission;
    private float durability;
    private bool destroyed;
    public int Node { get; private set; }
    public bool BeamOnly { get; private set; }
    public float CurrentHealth => destroyed ? 0f : durability;
    public void Initialize(BeachChapterMission owner, int node, bool beamOnly, float health) { mission = owner; Node = node; BeamOnly = beamOnly; durability = health; destroyed = false; }
    public void TakeDamage(float amount)
    {
        if (destroyed || BeamOnly || mission == null || !mission.CanDamageOperationTarget(Node) || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
        durability = Mathf.Max(0f, durability - amount);
        if (durability > 0f) return;
        if (!mission.OperationFacilityDestroyed(Node)) { durability = 1f; return; }
        destroyed = true;
        BeachVfx.Play(BeachVfx.Cue.Blast, transform.position + Vector3.up);
        gameObject.SetActive(false);
    }
    public bool ReceiveBeam(int attack) => !destroyed && BeamOnly && mission != null && mission.OperationBeamHit(Node, attack);
}
