using UnityEngine;

[CreateAssetMenu(menuName = "Beach/Combat Feedback VFX")]
public sealed class BeachCombatVfxSettings : ScriptableObject
{
    [SerializeField] private GameObject hit;
    [SerializeField] private GameObject shock;
    [SerializeField] private GameObject landing;
    [SerializeField] private Vector3Int activeEffects = new Vector3Int(8, 16, 24);
    [SerializeField] private Vector3Int activeCorpses = new Vector3Int(4, 7, 10);

    public GameObject Prefab(BeachVfx.Cue cue) => cue == BeachVfx.Cue.CombatHit ? hit : cue == BeachVfx.Cue.CombatShock ? shock : landing;
    public int EffectLimit(int quality) => Mathf.Clamp(activeEffects[quality], 1, 29);
    public int CorpseLimit(int quality) => Mathf.Clamp(activeCorpses[quality], 1, 16);
}
