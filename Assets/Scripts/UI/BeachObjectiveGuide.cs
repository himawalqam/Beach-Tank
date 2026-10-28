using TMPro;
using UnityEngine;

/// <summary>
/// Visible target pointer stays on screen even when the objective is behind the camera.
/// </summary>
public sealed class BeachObjectiveGuide : MonoBehaviour
{
    [SerializeField]
    private RectTransform pointer;
    [SerializeField]
    private RectTransform arrow;
    [SerializeField]
    private TextMeshProUGUI distanceLabel;
    [SerializeField]
    private RectTransform[] upperPanels;
    private readonly Vector3[] panelCorners = new Vector3[4];
    private Camera view;
    private Transform player;
    private Vector3 target;
    private bool visible;
    private string targetName = "任务目标";
    private string writtenName;
    private int writtenDistance = -1;

    public void AddUpperPanel(RectTransform panel)
    {
        if (panel == null) return;
        if (upperPanels != null && System.Array.IndexOf(upperPanels, panel) >= 0) return;
        int count = upperPanels != null ? upperPanels.Length : 0;
        var panels = new RectTransform[count + 1];
        if (count > 0) System.Array.Copy(upperPanels, panels, count);
        panels[count] = panel;
        upperPanels = panels;
    }

    public void Track(bool show, Vector3 position, Transform avatar, string objectiveName = "任务目标")
    {
        if (!isActiveAndEnabled) return;
        visible = show;
        target = position;
        player = avatar;
        targetName = string.IsNullOrEmpty(objectiveName) ? "任务目标" : objectiveName;
        if (pointer != null)
        {
            BeachUITransition.Set(pointer.gameObject, show);
        }

        if (view == null)
        {
            view = Camera.main;
        }
    }

    private void LateUpdate()
    {
        if (!visible || view == null || player == null || pointer == null) return;
        Vector3 projected = view.WorldToViewportPoint(target + Vector3.up * 2f);
        Vector2 direction = new Vector2(projected.x - 0.5f, projected.y - 0.5f);
        if (projected.z < 0)
        {
            direction = -direction;
        }

        Vector2 anchor = new Vector2(Mathf.Clamp(0.5f + direction.x, 0.1f, 0.9f), Mathf.Clamp(0.5f + direction.y, 0.24f, 0.75f));
        anchor = AvoidUpperPanels(anchor);
        pointer.anchorMin = pointer.anchorMax = anchor;
        pointer.anchoredPosition = Vector2.zero;
        if (arrow != null)
        {
            arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }

        Vector3 delta = target - player.position;
        delta.y = 0f;
        int distance = Mathf.CeilToInt(delta.magnitude);
        if (distanceLabel != null && (writtenName != targetName || writtenDistance != distance))
        {
            writtenName = targetName;
            writtenDistance = distance;
            distanceLabel.text = targetName + "\n" + distance + "m";
        }
    }

    private Vector2 AvoidUpperPanels(Vector2 anchor)
    {
        RectTransform parent = pointer.parent as RectTransform;
        if (parent == null || upperPanels == null) return anchor;
        Rect bounds = parent.rect;
        if (bounds.width <= 0f || bounds.height <= 0f) return anchor;

        float width = pointer.rect.width * Mathf.Abs(pointer.localScale.x) / bounds.width;
        float height = pointer.rect.height * Mathf.Abs(pointer.localScale.y) / bounds.height;
        float left = anchor.x - width * pointer.pivot.x;
        float right = anchor.x + width * (1f - pointer.pivot.x);
        foreach (RectTransform panel in upperPanels)
        {
            if (panel == null || !panel.gameObject.activeInHierarchy) continue;
            panel.GetWorldCorners(panelCorners);
            Vector3 lower = parent.InverseTransformPoint(panelCorners[0]);
            Vector3 upper = parent.InverseTransformPoint(panelCorners[2]);
            float panelLeft = (lower.x - bounds.xMin) / bounds.width;
            float panelRight = (upper.x - bounds.xMin) / bounds.width;
            float panelBottom = (lower.y - bounds.yMin) / bounds.height;
            float panelTop = (upper.y - bounds.yMin) / bounds.height;
            float bottom = anchor.y - height * pointer.pivot.y;
            float top = anchor.y + height * (1f - pointer.pivot.y);
            if (right <= panelLeft || left >= panelRight || top <= panelBottom || bottom >= panelTop) continue;

            anchor.y = Mathf.Max(0.24f, panelBottom - height * (1f - pointer.pivot.y) - 12f / bounds.height);
        }
        return anchor;
    }
}
