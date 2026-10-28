using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A compact countdown banner. It never advances mission time itself.
/// </summary>
public sealed class BeachWaitCountdown : MonoBehaviour
{
    private Image fill;
    private TextMeshProUGUI caption;
    private TextMeshProUGUI seconds;
    private int lastSecond = -1;
    private string lastCaption;
    private RectTransform missionPanel;
    private Transform bossHud;
    private Transform escortHud;

    public void Initialize(TMP_FontAsset font)
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(490f, 90f);
        missionPanel = transform.parent.Find("WaveBackdrop") as RectTransform;
        bossHud = transform.parent.Find("BossHUD");
        escortHud = transform.parent.Find("EscortHUD");
        var surface = Resources.Load<Sprite>("BeachCoastalKit/Surface");
        var background = gameObject.AddComponent<Image>();
        background.sprite = surface;
        background.type = Image.Type.Sliced;
        background.color = BeachShopPresentation.Paper;
        background.raycastTarget = false;
        caption = Label("Action", font, 24f);
        BeachUILayout.Region(caption.rectTransform, new Vector2(0.04f, 0.27f), new Vector2(0.79f, 0.97f));
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        seconds = Label("Seconds", font, 36f);
        BeachUILayout.Region(seconds.rectTransform, new Vector2(0.79f, 0.27f), new Vector2(0.97f, 0.97f));
        var track = new GameObject("Track", typeof(RectTransform), typeof(Image));
        track.transform.SetParent(transform, false);
        BeachUILayout.Region((RectTransform)track.transform, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.21f));
        track.GetComponent<Image>().color = new Color32(188, 200, 186, 255);
        track.GetComponent<Image>().raycastTarget = false;
        var bar = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(track.transform, false);
        BeachUILayout.Region((RectTransform)bar.transform, Vector2.zero, Vector2.one);
        fill = bar.GetComponent<Image>();
        fill.sprite = surface;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.raycastTarget = false;
        gameObject.SetActive(false);
    }

    public void Show(BeachMissionWait wait, bool visible)
    {
        visible &= wait.Visible;
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (!visible) return;
        float top = missionPanel != null ? -missionPanel.anchoredPosition.y + missionPanel.rect.height * 0.5f + 24f : 160f;
        if (bossHud != null && bossHud.gameObject.activeSelf) top += 78f;
        if (escortHud != null && escortHud.gameObject.activeSelf) top += 78f;
        ((RectTransform)transform).anchoredPosition = new Vector2(0f, -top - 45f);
        fill.fillAmount = wait.Progress;
        fill.color = wait.Advancing ? BeachShopPresentation.Sea : new Color32(170, 118, 52, 255);
        int remaining = Mathf.CeilToInt(wait.Remaining);
        if (remaining != lastSecond)
        {
            seconds.SetText("{0}s", remaining);
            lastSecond = remaining;
        }
        string text = wait.Caption + (wait.Advancing ? "" : "\n<size=75%>" + wait.BlockedBy + "</size>");
        if (text != lastCaption)
        {
            caption.text = text;
            lastCaption = text;
        }
    }

    private TextMeshProUGUI Label(string name, TMP_FontAsset font, float size)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        item.transform.SetParent(transform, false);
        var text = item.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.fontSizeMax = size;
        text.fontSizeMin = size - 3f;
        text.enableAutoSizing = true;
        text.color = BeachBreezeSkin.Ink;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        return text;
    }
}
