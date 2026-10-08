using UnityEngine;
using UnityEngine.UI;

/// <summary>Scrollable character cards share one responsive strip in the shop and collection.</summary>
public sealed class BeachRosterStrip : ScrollRect
{
    private Vector2 lastSize;
    protected override void OnEnable() { base.OnEnable(); lastSize = Vector2.zero; }
    protected override void LateUpdate()
    {
        if (viewport != null && viewport.rect.size != lastSize) Layout();
        base.LateUpdate();
    }
    public void Layout()
    {
        if (viewport == null || content == null || viewport.rect.width <= 0) return;
        lastSize = viewport.rect.size;
        float width = (lastSize.x - 24f) / 3.15f, step = width + 12f;
        int visible = 0;
        for (int i = 0; i < content.childCount; i++) if (content.GetChild(i).gameObject.activeSelf) visible++;
        content.sizeDelta = new Vector2(Mathf.Max(0, visible * step - 12f), lastSize.y);
        int slot = 0;
        for (int i = 0; i < content.childCount; i++)
        {
            var rect = (RectTransform)content.GetChild(i); if (!rect.gameObject.activeSelf) continue;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 0.5f);
            rect.pivot = new Vector2(0, 0.5f); rect.anchoredPosition = new Vector2(slot++ * step, 0); rect.sizeDelta = new Vector2(width, lastSize.y - 8);
        }
        float max = Mathf.Max(0, content.rect.width - viewport.rect.width);
        content.anchoredPosition = new Vector2(Mathf.Clamp(content.anchoredPosition.x, -max, 0), 0);
    }
    public void Show(int index)
    {
        Canvas.ForceUpdateCanvases(); Layout(); StopMovement();
        float max = Mathf.Max(0, content.rect.width - viewport.rect.width);
        float width = content.childCount > 0 ? ((RectTransform)content.GetChild(0)).rect.width : 0;
        int slot = 0;
        for (int i = 0; i < Mathf.Min(index, content.childCount); i++) if (content.GetChild(i).gameObject.activeSelf) slot++;
        content.anchoredPosition = new Vector2(-Mathf.Clamp(slot * (width + 12f), 0, max), 0);
    }
}
