using UnityEngine;

public static class BeachUILayout
{
    public static void Region(RectTransform rect, Vector2 min, Vector2 max)
    {
        if (rect == null) return;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    public static void Row(UnityEngine.UI.Button[] buttons, Rect region, float gap = 0.014f)
    {
        int count = 0;
        foreach (var button in buttons)
        {
            if (button != null && button.gameObject.activeSelf)
            {
                count++;
            }
        }

        if (count == 0) return;
        float width = (region.width - gap * (count - 1)) / count;
        int slot = 0;
        foreach (var button in buttons)
        {
            if (button == null || !button.gameObject.activeSelf) continue;
            float left = region.x + slot++ * (width + gap);
            Region((RectTransform)button.transform, new Vector2(left, region.y), new Vector2(left + width, region.yMax));
        }
    }
}
