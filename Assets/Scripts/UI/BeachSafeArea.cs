using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public sealed class BeachSafeArea : MonoBehaviour
{
    private RectTransform rect;
    private Rect previous;
    private Vector2Int previousSize;

    private void Awake()
    {
        rect = (RectTransform)transform;
        Apply();
    }

    private void Update()
    {
        if (previous != Screen.safeArea || previousSize.x != Screen.width || previousSize.y != Screen.height)
        {
            Apply();
        }
    }

    private void Apply()
    {
        previous = Screen.safeArea;
        previousSize = new Vector2Int(Screen.width, Screen.height);
        if (previousSize.x <= 0 || previousSize.y <= 0) return;
        rect.anchorMin = new Vector2(previous.xMin / previousSize.x, previous.yMin / previousSize.y);
        rect.anchorMax = new Vector2(previous.xMax / previousSize.x, previous.yMax / previousSize.y);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
