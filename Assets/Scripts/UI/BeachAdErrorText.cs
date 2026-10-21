using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 只在广告错误时启用滚动；沿用原 TMP、字体和文字区域，不修改场景布局。
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachAdErrorText : MonoBehaviour
{
    private TextMeshProUGUI label;
    private ScrollRect scroll;
    private ContentSizeFitter fitter;
    private TextAlignmentOptions originalAlignment;
    private bool originalWrapping;
    private bool originalAutoSizing;
    private bool originalRichText;
    private bool originalRaycast;
    private TextOverflowModes originalOverflow;

    public static void Show(TextMeshProUGUI target, string message)
    {
        if (target == null) return;
        var view = target.GetComponent<BeachAdErrorText>();
        if (view == null)
        {
            view = target.gameObject.AddComponent<BeachAdErrorText>();
        }

        view.ShowError(message);
    }

    public static void Restore(TextMeshProUGUI target)
    {
        if (target == null) return;
        var view = target.GetComponent<BeachAdErrorText>();
        if (view != null)
        {
            view.RestoreStyle();
        }
    }

    private void Initialize()
    {
        if (scroll != null) return;
        label = GetComponent<TextMeshProUGUI>();
        originalAlignment = label.alignment;
        originalWrapping = label.enableWordWrapping;
        originalAutoSizing = label.enableAutoSizing;
        originalRichText = label.richText;
        originalRaycast = label.raycastTarget;
        originalOverflow = label.overflowMode;
        RectTransform content = label.rectTransform;
        // 把现有文字矩形作为 viewport，精确保留用户调好的 anchor、Scale 和尺寸。
        var viewportObject = new GameObject(
            "AdErrorViewport",
            typeof(RectTransform),
            typeof(RectMask2D),
            typeof(Image),
            typeof(ScrollRect)
        );
        viewportObject.layer = gameObject.layer;
        var viewport = (RectTransform)viewportObject.transform;
        viewport.SetParent(content.parent, false);
        viewport.SetSiblingIndex(content.GetSiblingIndex());
        viewport.anchorMin = content.anchorMin;
        viewport.anchorMax = content.anchorMax;
        viewport.pivot = content.pivot;
        viewport.sizeDelta = content.sizeDelta;
        viewport.anchoredPosition3D = content.anchoredPosition3D;
        viewport.localRotation = content.localRotation;
        viewport.localScale = content.localScale;
        viewportObject.GetComponent<Image>().color = Color.clear;
        content.SetParent(viewport, false);
        content.localScale = Vector3.one;
        content.localRotation = Quaternion.identity;
        scroll = viewportObject.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        fitter = gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
    }

    private void ShowError(string message)
    {
        Initialize();
        RectTransform content = label.rectTransform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.enableWordWrapping = true;
        label.enableAutoSizing = false;
        // 长错误不缩成手机上无法阅读的小字。
        label.richText = false;
        label.raycastTarget = false;
        label.overflowMode = TextOverflowModes.Overflow;
        label.text = "错误详情（上下滑动查看）\n" + message;
        fitter.enabled = true;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.enabled = true;
        scroll.GetComponent<Image>().raycastTarget = true;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void RestoreStyle()
    {
        if (scroll == null) return;
        scroll.StopMovement();
        scroll.enabled = false;
        scroll.GetComponent<Image>().raycastTarget = false;
        fitter.enabled = false;
        var content = label.rectTransform;
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 0.5f);
        content.anchoredPosition = content.sizeDelta = Vector2.zero;
        label.alignment = originalAlignment;
        label.enableWordWrapping = originalWrapping;
        label.enableAutoSizing = originalAutoSizing;
        label.richText = originalRichText;
        label.raycastTarget = originalRaycast;
        label.overflowMode = originalOverflow;
    }
}
