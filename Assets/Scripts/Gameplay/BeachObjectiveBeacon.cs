using TMPro;
using UnityEngine;

/// <summary>
/// One unmistakable world marker follows the current mission target.
/// </summary>
public sealed class BeachObjectiveBeacon : MonoBehaviour
{
    private TextMeshPro label;
    private Camera view;

    public void Initialize(Material material, TMP_FontAsset font, float radius)
    {
        var ringObject = new GameObject("Blue objective zone");
        ringObject.transform.SetParent(transform, false);
        var ring = ringObject.AddComponent<LineRenderer>();
        ring.sharedMaterial = material;
        ring.useWorldSpace = false;
        ring.positionCount = 49;
        ring.widthMultiplier = 0.09f;
        ring.loop = true;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < 49; i++)
        {
            float angle = i * Mathf.PI / 24;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.12f, Mathf.Sin(angle) * radius));
        }

        var pillarObject = new GameObject("Objective light pillar");
        pillarObject.transform.SetParent(transform, false);
        var pillar = pillarObject.AddComponent<LineRenderer>();
        pillar.sharedMaterial = material;
        pillar.useWorldSpace = false;
        pillar.positionCount = 2;
        pillar.widthMultiplier = 0.1f;
        pillar.SetPosition(0, Vector3.up * 0.3f);
        pillar.SetPosition(1, Vector3.up * 3f);
        pillar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var title = new GameObject("Objective name");
        title.transform.SetParent(transform, false);
        title.transform.localPosition = Vector3.up * 6.5f;
        label = title.AddComponent<TextMeshPro>();
        if (font != null)
        {
            label.font = font;
        }

        label.fontSize = 3.4f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.8f, 1f, 1f);
        label.rectTransform.sizeDelta = new Vector2(16, 3);
        title.SetActive(false);
        view = Camera.main;
    }

    public void Show(Vector3 position, string text)
    {
        transform.position = position;
        if (label != null && label.text != text)
        {
            label.text = text;
        }
    }

    private void LateUpdate()
    {
        if (view != null && label != null && label.gameObject.activeSelf)
        {
            label.transform.rotation = view.transform.rotation;
        }
    }
}
