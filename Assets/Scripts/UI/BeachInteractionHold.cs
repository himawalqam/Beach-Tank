using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Only the finger that starts an installation can release it.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachInteractionHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private BeachRunController owner;
    private UnityEngine.UI.Button button;
    private int pointer = int.MinValue;
    private bool suppressClick;

    public bool IsPressed => pointer != int.MinValue;

    public void Bind(BeachRunController controller)
    {
        Release();
        owner = controller;
        button = GetComponent<UnityEngine.UI.Button>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (IsPressed || eventData.button != PointerEventData.InputButton.Left) return;
        suppressClick = false;
        if (owner == null || button == null || !button.IsInteractable() || !owner.BeginInteractionHold()) return;
        pointer = eventData.pointerId;
        suppressClick = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == pointer)
        {
            Release();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (eventData.pointerId == pointer)
        {
            Release();
        }
    }

    public bool ConsumeClick()
    {
        bool consumed = suppressClick;
        suppressClick = false;
        return consumed;
    }

    public void Cancel() => Release();

    private void Release()
    {
        if (IsPressed && owner != null)
        {
            owner.EndInteractionHold();
        }

        pointer = int.MinValue;
    }

    private void OnDisable() => Release();

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            Release();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            Release();
        }
    }
}
