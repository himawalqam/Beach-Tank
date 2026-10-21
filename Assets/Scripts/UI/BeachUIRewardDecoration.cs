using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class BeachUIRewardDecoration
{
    public static void Apply(Button button)
    {
        if (button == null) return;
        var child = button.transform.Find("VideoRewardIcon");
        if (child == null)
        {
            var go = new GameObject("VideoRewardIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(BeachVideoIcon));
            go.transform.SetParent(button.transform, false);
            child = go.transform;
        }

        var icon = child.GetComponent<BeachVideoIcon>();
        icon.raycastTarget = false;
        icon.color = new Color32(34, 76, 96, 255);
        var rect = (RectTransform)child;
        rect.anchorMin = rect.anchorMax = new Vector2(0.075f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(28f, 28f);
        rect.anchoredPosition = Vector2.zero;
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
        {
            label.margin = new Vector4(34f, 0, 8f, 0);
            label.color = icon.color;
        }

        var inheritedIcon = button.transform.Find("IdentityIcon");
        if (inheritedIcon != null)
        {
            inheritedIcon.gameObject.SetActive(false);
        }

        var image = button.GetComponent<Image>();
        if (image != null)
        {
            var variant = button.GetComponent<BeachUIVariant>();
            if (variant != null && variant.RewardBackground != null)
            {
                image.sprite = variant.RewardBackground;
            }

            image.color = Color.white;
        }
    }
}
