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
    private Camera view;
    private Transform player;
    private Vector3 target;
    private bool visible;

    public void Track(bool show, Vector3 position, Transform avatar)
    {
        if (!isActiveAndEnabled) return;
        visible = show;
        target = position;
        player = avatar;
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
        pointer.anchorMin = pointer.anchorMax = anchor;
        pointer.anchoredPosition = Vector2.zero;
        if (arrow != null)
        {
            arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }

        distanceLabel.text = "任务目标\n" + Mathf.CeilToInt(Vector3.Distance(player.position, target)) + "m";
    }
}
