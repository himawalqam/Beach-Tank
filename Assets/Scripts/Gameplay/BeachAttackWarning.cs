using UnityEngine;

/// <summary>
/// Owner-held ground telegraph. Its outer edge always matches the damage radius.
/// </summary>
public sealed class BeachAttackWarning : MonoBehaviour
{
    private Vector3 center;
    private float radius;
    private MeshFxPlayer mesh;
    private LineRenderer boundary;
    private bool wasLocked;
    private bool fading;
    private float fade;

    public static void Show(ref BeachAttackWarning warning, Transform owner, Vector3 point, float hitRadius, bool? locked = null)
    {
        if (warning == null)
        {
            var prefab = Resources.Load<GameObject>("BeachCombat/SkyWarning");
            var root = prefab != null ? Instantiate(prefab, owner) : new GameObject("Ground warning");
            root.transform.SetParent(owner, false);
            warning = root.AddComponent<BeachAttackWarning>();
            warning.mesh = root.GetComponent<MeshFxPlayer>();
            var edge = new GameObject("Warning boundary");
            edge.transform.SetParent(root.transform, false);
            warning.boundary = edge.AddComponent<LineRenderer>();
            warning.boundary.useWorldSpace = false;
            warning.boundary.positionCount = 49;
            warning.boundary.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            warning.boundary.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            warning.boundary.receiveShadows = false;
        }

        warning.center = point + Vector3.up * 0.12f;
        warning.radius = hitRadius;
        warning.Place();
        bool opening = !warning.gameObject.activeSelf || warning.fading;
        warning.gameObject.SetActive(true);
        warning.fading = false;
        warning.boundary.enabled = locked.HasValue;
        if (locked.HasValue)
        {
            warning.boundary.widthMultiplier = locked.Value ? 0.09f : 0.04f;
            warning.boundary.startColor = warning.boundary.endColor = locked.Value ? new Color(1f, 0.25f, 0.15f) : new Color(1f, 0.7f, 0.2f);
            float sweep = locked.Value ? Mathf.PI * 2 : Mathf.PI * 1.5f;
            for (int i = 0; i < 49; i++)
            {
                float a = sweep * i / 48;
                warning.boundary.SetPosition(i, new Vector3(Mathf.Cos(a), 0.02f, Mathf.Sin(a)));
            }

            foreach (var renderer in warning.GetComponentsInChildren<Renderer>())
            {
                if (renderer != warning.boundary)
                {
                    renderer.enabled = locked.Value;
                }
            }
        }

        if (warning.mesh != null && (opening || locked.GetValueOrDefault() != warning.wasLocked))
        {
            warning.mesh.Play();
        }

        warning.wasLocked = locked.GetValueOrDefault();
    }

    public void Hide()
    {
        if (gameObject.activeSelf && !fading)
        {
            fading = true;
            fade = 0.15f;
        }
    }

    private void Update()
    {
        if (!fading) return;
        fade -= Time.unscaledDeltaTime;
        if (boundary != null)
        {
            boundary.widthMultiplier = Mathf.Max(0f, fade / 0.15f) * 0.09f;
        }

        if (fade <= 0f)
        {
            fading = false;
            gameObject.SetActive(false);
        }
    }

    private void LateUpdate() => Place();

    private void Place()
    {
        transform.SetPositionAndRotation(center, Quaternion.identity);
        var parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(radius / parentScale.x, 1f / parentScale.y, radius / parentScale.z);
    }
}
