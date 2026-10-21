using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Layout-preview-only pointer handler. Never forwards a command to gameplay.
/// </summary>
public sealed class BeachControlDrag : MonoBehaviour, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler
{
    public BeachLayoutEditor Owner { get; set; }
    public int Index { get; set; }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left)
        {
            Owner.Select(Index);
        }
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left)
        {
            Owner.Move(Index, e.position, e.pressEventCamera);
        }
    }
}
