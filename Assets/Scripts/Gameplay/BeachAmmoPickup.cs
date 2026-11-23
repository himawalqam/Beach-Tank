using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class BeachAmmoPickup : MonoBehaviour
{
    private static readonly List<BeachAmmoPickup> active = new List<BeachAmmoPickup>(6);
    private PlayerCombat recipient;
    private float expires;

    public static void Drop(Vector3 point, PlayerCombat weapon)
    {
        if (!Application.isPlaying || active.Count >= 6) return;
        var prefab = Resources.Load<GameObject>("BeachOverhaul/ammo-case");
        if (prefab == null || weapon == null || !TryFindDropSurface(point, weapon.gameObject.scene, out Vector3 surface)) return;
        var go = Instantiate(prefab, surface, Quaternion.identity);
        foreach (var collider in go.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        var pickup = go.AddComponent<BeachAmmoPickup>();
        pickup.recipient = weapon;
        pickup.expires = Time.time + 25f;
        active.Add(pickup);
    }

    private static bool TryFindDropSurface(Vector3 point, Scene scene, out Vector3 surface)
    {
        surface = point;
        float nearest = float.PositiveInfinity;
        var hits = Physics.RaycastAll(point + Vector3.up * 0.1f, Vector3.down, Mathf.Infinity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.distance >= nearest || hit.normal.y <= 0f || hit.collider.gameObject.scene != scene
                || !BeachSkillGround.IsFloor(hit.collider)) continue;

            nearest = hit.distance;
            surface.y = hit.point.y + 0.04f;
        }

        return nearest < float.PositiveInfinity;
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
