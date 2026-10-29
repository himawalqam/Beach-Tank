using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the mission clock without advancing it or covering the opening feedback.
/// </summary>
public sealed class BeachWaitCountdown : MonoBehaviour
{
    [SerializeField] private Image fill;
    [SerializeField] private TextMeshProUGUI seconds;
    [SerializeField] private TextMeshProUGUI unit;
    private readonly Vector3[] corners = new Vector3[4];
    private RectTransform rect;
    private RectTransform parent;
    private RectTransform missionPanel;
    private int lastSecond = -1;
    private bool initialized;

    public void Initialize(TMP_FontAsset font)
    {
        rect = (RectTransform)transform;
        parent = transform.parent as RectTransform;
        missionPanel = parent != null ? parent.Find("WaveBackdrop") as RectTransform : null;
        initialized = missionPanel != null && fill != null && seconds != null && unit != null;
        if (!initialized)
        {
            Debug.LogError("Countdown prefab is missing its display references.", this);
            gameObject.SetActive(false);
            return;
        }
        if (font != null)
        {
            foreach (var label in new[] { seconds, unit })
            {
                label.font = font;
            }
        }
        gameObject.SetActive(false);
    }

    public void Show(BeachMissionWait wait, bool visible)
    {
        visible &= initialized && wait.Visible;
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (!visible) return;
        Position();
        fill.fillAmount = 1f - wait.Progress;
        fill.color = wait.Advancing ? Color.white : new Color(0.65f, 0.72f, 0.72f, 1f);
        int remaining = Mathf.CeilToInt(wait.Remaining);
        if (remaining != lastSecond)
        {
            seconds.SetText("{0}", remaining);
            lastSecond = remaining;
        }
    }

    private void Position()
    {
        missionPanel.GetWorldCorners(corners);
        float right = parent.InverseTransformPoint(corners[2]).x;
        float bottom = parent.InverseTransformPoint(corners[0]).y;
        rect.anchoredPosition = new Vector2(right - 62f - parent.rect.center.x, bottom + 34f - parent.rect.yMax);
    }
}
