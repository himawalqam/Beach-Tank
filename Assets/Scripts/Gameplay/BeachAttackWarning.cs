using UnityEngine;

/// <summary>
/// Owner-held ground telegraph. Its outer edge always matches the damage radius.
/// </summary>
public sealed class BeachAttackWarning : MonoBehaviour
{
    private const int Segments = 64;
    private const float FadeSeconds = 0.15f;
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private Vector3 center;
    private float radius;
    private MeshFxPlayer mesh;
    private LineRenderer boundary;
    private LineRenderer brackets;
    private MaterialPropertyBlock block;
    private readonly Vector3[] edgePoints = new Vector3[Segments + 1];
    private readonly Vector3[] bracketPoints = new Vector3[Segments + 1];
    private float openedAt;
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
            root.SetActive(false);
            warning = root.AddComponent<BeachAttackWarning>();
            warning.mesh = root.GetComponent<MeshFxPlayer>();
            if (warning.mesh != null)
            {
                // Evaluate once from the warning clock so fading cannot be overwritten by MeshFx.Update.
                warning.mesh.enabled = false;
            }

            warning.block = new MaterialPropertyBlock();
            warning.boundary = warning.NewLine("Exact danger perimeter");
            warning.brackets = warning.NewLine("Warning lock brackets");
            warning.brackets.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.018f, 1f), new Keyframe(0.19f, 1f), new Keyframe(0.215f, 0f),
                new Keyframe(0.25f, 0f), new Keyframe(0.268f, 1f), new Keyframe(0.44f, 1f), new Keyframe(0.465f, 0f),
                new Keyframe(0.5f, 0f), new Keyframe(0.518f, 1f), new Keyframe(0.69f, 1f), new Keyframe(0.715f, 0f),
                new Keyframe(0.75f, 0f), new Keyframe(0.768f, 1f), new Keyframe(0.94f, 1f), new Keyframe(0.965f, 0f),
                new Keyframe(1f, 0f)
            );
        }

        bool opening = !warning.gameObject.activeSelf || warning.fading;
        bool isLocked = locked.GetValueOrDefault(true);
        warning.center = point + Vector3.up * 0.12f;
        warning.radius = Mathf.Max(0.01f, hitRadius);
        warning.Place();
        warning.gameObject.SetActive(true);
        warning.fading = false;
        if (opening || isLocked != warning.wasLocked)
        {
            warning.openedAt = Time.time;
        }

        warning.wasLocked = isLocked;
        warning.Draw(Time.time);
    }

    private LineRenderer NewLine(string title)
    {
        var go = new GameObject(title);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = Segments + 1;
        line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        line.numCornerVertices = 1;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    public void Hide()
    {
        if (gameObject.activeSelf && !fading)
        {
            fading = true;
            fade = FadeSeconds;
        }
    }

    private void Update()
    {
        if (!fading) return;
        fade -= Time.unscaledDeltaTime;
        if (fade <= 0f)
        {
            fading = false;
            gameObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        Place();
        Draw(Time.time);
    }

    private void Draw(float now)
    {
        float visibility = fading ? Mathf.Clamp01(fade / FadeSeconds) : 1f;
        float age = Mathf.Max(0f, now - openedAt);
        Color tint = wasLocked ? new Color(1f, 0.22f, 0.08f, visibility) : new Color(1f, 0.7f, 0.18f, visibility * 0.9f);
        boundary.enabled = true;
        boundary.widthMultiplier = wasLocked ? 0.095f : 0.06f;
        boundary.startColor = boundary.endColor = tint;
        brackets.widthMultiplier = wasLocked ? 0.055f : 0.035f;
        tint.a *= wasLocked ? 0.62f + 0.14f * Mathf.Sin(age * 7f) : 0.6f;
        brackets.startColor = brackets.endColor = tint;
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            edgePoints[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0.02f, Mathf.Sin(angle) * radius);
            angle += age * (wasLocked ? -0.22f : 0.45f);
            bracketPoints[i] = center + new Vector3(Mathf.Cos(angle) * radius * 0.82f, 0.025f, Mathf.Sin(angle) * radius * 0.82f);
        }

        boundary.SetPositions(edgePoints);
        brackets.SetPositions(bracketPoints);
        if (mesh == null) return;
        mesh.Evaluate(age);
        foreach (var layer in mesh.layers)
        {
            if (layer.renderer == null) continue;
            layer.renderer.enabled = wasLocked;
            layer.renderer.GetPropertyBlock(block);
            block.SetFloat(AlphaId, block.GetFloat(AlphaId) * visibility * 0.65f);
            layer.renderer.SetPropertyBlock(block);
        }
    }

    private void Place()
    {
        transform.SetPositionAndRotation(center, Quaternion.identity);
        var parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(radius / parentScale.x, 1f / parentScale.y, radius / parentScale.z);
    }
}
