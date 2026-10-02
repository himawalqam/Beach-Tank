using UnityEngine;
using UnityEngine.UI;

/// <summary>Small menu buttons and slider tracks remain easy to touch without changing their artwork.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class BeachTouchHitArea : MonoBehaviour
{
    [SerializeField] private float minimum = 80f;
    private Graphic graphic;
    private void OnEnable() { graphic = GetComponent<Graphic>(); Refresh(); }
    private void LateUpdate() => Refresh();
    public void Refresh()
    {
        if (graphic == null) graphic = GetComponent<Graphic>();
        if (graphic == null) return;
        Vector2 size = graphic.rectTransform.rect.size;
        float horizontal = Mathf.Max(0, (minimum - size.x) * .5f), vertical = Mathf.Max(0, (minimum - size.y) * .5f);
        var padding = new Vector4(-horizontal, -vertical, -horizontal, -vertical);
        if (graphic.raycastPadding != padding) graphic.raycastPadding = padding;
    }
}
