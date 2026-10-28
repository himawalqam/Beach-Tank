using UnityEngine;

/// <summary>
/// The shade covers the entire Canvas; the card stays centered inside the usable safe area.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(100)]
public sealed class BeachFullScreenModal : MonoBehaviour
{
    [SerializeField]
    private RectTransform safeArea;
    [SerializeField]
    private RectTransform content;
    [SerializeField]
    private bool fullPage;

    [System.Serializable]
    private sealed class SafeRegion
    {
        public RectTransform rect;
        public Vector2 anchorMin;
        public Vector2 anchorMax;
    }

    [SerializeField]
    private SafeRegion[] safeRegions;
    private readonly Vector3[] corners = new Vector3[4];

    public void Configure(RectTransform safe, RectTransform card, bool page)
    {
        safeArea = safe;
        content = card;
        fullPage = page;
        if (card == null && (safeRegions == null || safeRegions.Length == 0))
        {
            // Screens such as control settings have several siblings instead of a single card.
            safeRegions = new SafeRegion[transform.childCount];
            for (int i = 0; i < safeRegions.Length; i++)
            {
                var child = (RectTransform)transform.GetChild(i);
                safeRegions[i] = new SafeRegion {
                    rect = child,
                    anchorMin = child.anchorMin,
                    anchorMax = child.anchorMax
                };
            }
        }

        Refresh();
    }

    private void OnEnable() => Refresh();

    private void LateUpdate() => Refresh();

    public void Refresh()
    {
        var shade = GetComponent<UnityEngine.UI.Image>();
        if (shade != null)
        {
            // Only the full-screen shade is rectangular; the separate content card keeps its artwork.
            shade.sprite = null;
            shade.type = UnityEngine.UI.Image.Type.Simple;
            shade.preserveAspect = false;
        }
        if (safeArea == null) return;
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;
        var root = (RectTransform)canvas.rootCanvas.transform;
        var panel = (RectTransform)transform;
        root.GetWorldCorners(corners);
        Vector2 minimum = safeArea.InverseTransformPoint(corners[0]);
        Vector2 maximum = safeArea.InverseTransformPoint(corners[2]);
        Vector2 low = minimum - safeArea.rect.min;
        Vector2 high = maximum - safeArea.rect.max;
        if (panel.anchorMin != Vector2.zero)
        {
            panel.anchorMin = Vector2.zero;
        }

        if (panel.anchorMax != Vector2.one)
        {
            panel.anchorMax = Vector2.one;
        }

        if ((panel.offsetMin - low).sqrMagnitude > 0.01f)
        {
            panel.offsetMin = low;
        }

        if ((panel.offsetMax - high).sqrMagnitude > 0.01f)
        {
            panel.offsetMax = high;
        }

        if (content == null)
        {
            if (safeRegions == null || panel.rect.width <= 0 || panel.rect.height <= 0) return;
            Vector2 origin = panel.InverseTransformPoint(safeArea.TransformPoint(safeArea.rect.min));
            origin = new Vector2((origin.x - panel.rect.xMin) / panel.rect.width, (origin.y - panel.rect.yMin) / panel.rect.height);
            Vector2 span = new Vector2(safeArea.rect.width / panel.rect.width, safeArea.rect.height / panel.rect.height);
            foreach (var region in safeRegions)
            {
                if (region.rect == null) continue;
                Vector2 start = origin + Vector2.Scale(region.anchorMin, span);
                Vector2 end = origin + Vector2.Scale(region.anchorMax, span);
                if ((region.rect.anchorMin - start).sqrMagnitude > 0.00000001f)
                {
                    region.rect.anchorMin = start;
                }

                if ((region.rect.anchorMax - end).sqrMagnitude > 0.00000001f)
                {
                    region.rect.anchorMax = end;
                }
            }

            return;
        }

        Vector2 center = panel.InverseTransformPoint(safeArea.TransformPoint(safeArea.rect.center));
        if ((content.anchoredPosition - center).sqrMagnitude > 0.01f)
        {
            content.anchoredPosition = center;
        }

        if (fullPage)
        {
            Vector2 size = safeArea.rect.size - new Vector2(48, 48);
            size.x = Mathf.Max(1, size.x);
            size.y = Mathf.Max(1, size.y);
            if ((content.sizeDelta - size).sqrMagnitude > 0.01f)
            {
                content.sizeDelta = size;
            }
        }
    }
}
