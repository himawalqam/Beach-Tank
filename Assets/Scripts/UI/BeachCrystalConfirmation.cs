using System;
using TMPro;
using UnityEngine;

/// <summary>
/// One explicit confirmation before a crystal purchase; closing never invokes the payment.
/// </summary>
public sealed class BeachCrystalConfirmation
{
    private readonly GameObject panel;
    private readonly TextMeshProUGUI heading;
    private readonly TextMeshProUGUI detail;
    private readonly UnityEngine.UI.Button confirm;
    private readonly UnityEngine.UI.Button cancel;
    private Action accepted;
    private Action cancelled;

    public bool IsOpen => panel != null && panel.activeSelf;

    public BeachCrystalConfirmation(
        GameObject template,
        TextMeshProUGUI detailTemplate,
        UnityEngine.UI.Button confirmTemplate,
        UnityEngine.UI.Button cancelTemplate
    )
    {
        panel = UnityEngine.Object.Instantiate(template, template.transform.parent);
        panel.name = "CrystalConfirmation";
        panel.SetActive(false);
        heading = panel.transform.Find("Card/Title").GetComponent<TextMeshProUGUI>();
        detail = FindClone(detailTemplate);
        confirm = FindClone(confirmTemplate);
        cancel = FindClone(cancelTemplate);
        foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.gameObject.SetActive(button == confirm || button == cancel);
        }

        foreach (var label in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (label != heading && label != detail && !label.transform.IsChildOf(confirm.transform) && !label.transform.IsChildOf(cancel.transform))
            {
                label.gameObject.SetActive(false);
            }
        }

        BeachUILayout.Region(detail.rectTransform, new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.72f));
        BeachUILayout.Region((RectTransform)confirm.transform, new Vector2(0.08f, 0.08f), new Vector2(0.48f, 0.27f));
        BeachUILayout.Region((RectTransform)cancel.transform, new Vector2(0.52f, 0.08f), new Vector2(0.92f, 0.27f));
        detail.enableWordWrapping = true;
        detail.enableAutoSizing = true;
        detail.fontSizeMax = 30f;
        detail.fontSizeMin = 22f;
        foreach (var button in new[] { confirm, cancel })
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = 28f;
            label.enableWordWrapping = true;
            var video = button.transform.Find("VideoRewardIcon");
            if (video != null)
            {
                video.gameObject.SetActive(false);
            }

            label.margin = new Vector4(8f, 0f, 8f, 0f);
        }

        confirm.onClick.AddListener(Confirm);
        cancel.onClick.AddListener(Close);
    }

    private T FindClone<T>(T original) where T : Component
    {
        foreach (var component in panel.GetComponentsInChildren<T>(true))
        {
            if (component.name == original.name) return component;
        }

        throw new InvalidOperationException("Missing crystal confirmation template: " + original.name);
    }

    public void Open(string purchase, int cost, int crystals, Action onConfirmed, Action onCancelled = null)
    {
        if (IsOpen) return;
        accepted = onConfirmed;
        cancelled = onCancelled;
        heading.text = "确认消耗海晶";
        detail.text = purchase + "\n是否消耗 " + cost + " 海晶？\n当前拥有 " + crystals + " 海晶";
        confirm.GetComponentInChildren<TextMeshProUGUI>().text = "确认消耗 " + cost + " 海晶";
        cancel.GetComponentInChildren<TextMeshProUGUI>().text = "取消";
        confirm.interactable = crystals >= cost;
        panel.transform.SetAsLastSibling();
        BeachUITransition.Set(panel, true, true);
    }

    public void Confirm()
    {
        if (!IsOpen || !confirm.interactable) return;
        var callback = accepted;
        accepted = cancelled = null;
        BeachUITransition.Set(panel, false, true);
        callback?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        var callback = cancelled;
        accepted = cancelled = null;
        BeachUITransition.Set(panel, false, true);
        callback?.Invoke();
    }
}
