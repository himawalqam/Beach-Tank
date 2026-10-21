using UnityEngine;

/// <summary>
/// Authored entry lane shared by reinforcement warnings and actual enemy arrivals.
/// </summary>
public sealed class BeachSpawnGate : MonoBehaviour
{
    public string title = "港口入口";
    public bool water;
    public float spread = 6f;
    public TMPro.TMP_FontAsset labelFont;
    private LineRenderer warning;
    private LineRenderer pillar;
    private TMPro.TextMeshPro label;
    private float until;

    public void CancelTelegraph()
    {
        until = 0f;
        if (warning != null)
        {
            warning.gameObject.SetActive(false);
        }
    }

    public void Telegraph(float duration)
    {
        until = Time.time + duration;
        if (warning == null)
        {
            warning = new GameObject("Reinforcement warning").AddComponent<LineRenderer>();
            warning.transform.SetParent(transform, false);
            warning.sharedMaterial = Resources.Load<Material>("BeachAnime/Warning");
            warning.loop = true;
            warning.useWorldSpace = false;
            warning.positionCount = 32;
            warning.startWidth = warning.endWidth = 0.14f;
            warning.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16;
                warning.SetPosition(i, new Vector3(Mathf.Cos(a) * 3, 0.15f, Mathf.Sin(a) * 3));
            }

            pillar = new GameObject("Arrival beacon").AddComponent<LineRenderer>();
            pillar.transform.SetParent(warning.transform, false);
            pillar.sharedMaterial = warning.sharedMaterial;
            pillar.useWorldSpace = false;
            pillar.positionCount = 2;
            pillar.widthMultiplier = 0.2f;
            pillar.SetPosition(0, Vector3.up * 0.15f);
            pillar.SetPosition(1, Vector3.up * 5.5f);
            pillar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            label = new GameObject("Arrival title").AddComponent<TMPro.TextMeshPro>();
            label.transform.SetParent(warning.transform, false);
            label.transform.localPosition = Vector3.up * 6;
            if (labelFont != null)
            {
                label.font = labelFont;
            }

            label.fontSize = 1.1f;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.color = new Color(1, 0.72f, 0.3f);
            label.rectTransform.sizeDelta = new Vector2(10, 2);
            label.text = title;
        }

        warning.gameObject.SetActive(true);
        warning.enabled = true;
    }

    private void Update()
    {
        if (warning == null) return;
        warning.enabled = Time.time < until;
        if (pillar != null)
        {
            pillar.enabled = warning.enabled;
        }

        if (label != null)
        {
            label.gameObject.SetActive(warning.enabled);
            if (Camera.main != null)
            {
                label.transform.rotation = Camera.main.transform.rotation;
            }
        }

        if (warning.enabled)
        {
            warning.startColor = warning.endColor = new Color(1, 0.36f, 0.06f, 0.6f + 0.35f * Mathf.Sin(Time.time * 9));
        }
    }

    private void OnDisable()
    {
        if (warning != null)
        {
            warning.gameObject.SetActive(false);
        }
    }
}
