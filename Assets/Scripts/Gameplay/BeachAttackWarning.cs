using UnityEngine;

/// <summary>Owner-held ground telegraph. Its outer edge always matches the damage radius.</summary>
public sealed class BeachAttackWarning : MonoBehaviour
{
    private Vector3 center;
    private float radius;
    private MeshFxPlayer mesh;

    public static void Show(ref BeachAttackWarning warning, Transform owner, Vector3 point, float hitRadius)
    {
        if (warning == null)
        {
            var prefab = Resources.Load<GameObject>("BeachCombat/SkyWarning");
            if (prefab == null) return;
            var root = Instantiate(prefab, owner);
            warning = root.AddComponent<BeachAttackWarning>();
            warning.mesh = root.GetComponent<MeshFxPlayer>();
        }
        warning.center = point + Vector3.up * .12f;
        warning.radius = hitRadius;
        warning.Place();
        warning.gameObject.SetActive(true);
        warning.mesh.Play();
    }

    public void Hide() => gameObject.SetActive(false);
    private void LateUpdate() => Place();
    private void Place()
    {
        transform.SetPositionAndRotation(center, Quaternion.identity);
        var parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(radius / parentScale.x, 1f / parentScale.y, radius / parentScale.z);
    }
}
