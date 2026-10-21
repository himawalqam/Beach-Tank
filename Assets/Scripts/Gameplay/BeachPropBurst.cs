using UnityEngine;

/// <summary>
/// World feedback uses shared pools, independently of prop damage.
/// </summary>
public sealed class BeachPropBurst : MonoBehaviour
{
    public static void Show(Vector3 start, Vector3 end, bool explosion, Transform parent = null)
    {
        BeachVfx.Play(explosion ? BeachVfx.Cue.PowderBlast : BeachVfx.Cue.ArtilleryBurst, explosion ? start + Vector3.up * 0.4f : end);
        if (explosion)
        {
            BeachAbilityRing.Create(start, new Color(1f, 0.65f, 0.12f), 6f);
        }
        else
        {
            BeachCombatBeam.Pulse(start, end, new Color(1f, 0.85f, 0.3f));
        }
    }
}
