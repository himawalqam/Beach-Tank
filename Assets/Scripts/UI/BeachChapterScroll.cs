using UnityEngine.EventSystems;

/// <summary>
/// Native multi-touch ScrollRect gestures, followed by the menu's page snap.
/// </summary>
public sealed class BeachChapterScroll : UnityEngine.UI.ScrollRect
{
    public BeachChapterMenu Owner { get; set; }

    public override void OnBeginDrag(PointerEventData data)
    {
        Owner?.BeginSwipe();
        base.OnBeginDrag(data);
    }

    public override void OnEndDrag(PointerEventData data)
    {
        base.OnEndDrag(data);
        Owner?.EndSwipe(data.delta.x);
    }

    public override void OnScroll(PointerEventData data)
    {
        Owner?.BeginSwipe();
        base.OnScroll(data);
        Owner?.EndSwipe(0f);
    }
}
