using UnityEngine;

/// <summary>Rebind only player-owned references when a future, compatible character prefab is selected.</summary>
public static class BeachCharacterBinding
{
    public static bool Compatible(GameObject prefab) => prefab != null && prefab.GetComponent<PlayerController>() != null
        && prefab.GetComponent<PlayerCombat>() != null && prefab.GetComponent<Health>() != null && prefab.GetComponent<PlayerInputRouter>() != null
        && prefab.GetComponent<PlayerWaterRefuge>() != null && prefab.GetComponent<PlayerAnimation>() != null && prefab.GetComponent<Animator>() != null;
}
