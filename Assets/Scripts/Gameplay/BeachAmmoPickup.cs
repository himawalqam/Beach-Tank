using System.Collections.Generic;
using UnityEngine;

public sealed class BeachAmmoPickup : MonoBehaviour
{
    private static readonly List<BeachAmmoPickup> active = new List<BeachAmmoPickup>(6);
    private PlayerCombat recipient;
    private float expires;

    public static void Drop(Vector3 point, PlayerCombat weapon)
    {
        if (!Application.isPlaying || active.Count >= 6) return;
        var prefab = Resources.Load<GameObject>("BeachOverhaul/ammo-case");
        if (prefab == null) return;
        var go = Instantiate(prefab, point, Quaternion.identity);
        foreach (var collider in go.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        var pickup = go.AddComponent<BeachAmmoPickup>();
        pickup.recipient = weapon;
        pickup.expires = Time.time + 25f;
        active.Add(pickup);
    }

    public static void Clear()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i] != null)
            {
                Destroy(active[i].gameObject);
            }
        }

        active.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => active.Clear();

    private void Update()
    {
        if (recipient == null || Time.time >= expires)
        {
            Destroy(gameObject);
            return;
        }

        if ((recipient.transform.position - transform.position).sqrMagnitude > recipient.PickupRadius * recipient.PickupRadius || recipient.ReserveAmmo >= WeaponAmmo.ReserveLimit)
        {
            return;
        }

        recipient.AddReserveAmmo(18);
        BeachVfx.Play(BeachVfx.Cue.Collect, transform.position);
        Destroy(gameObject);
    }

    private void OnDestroy() => active.Remove(this);
}
