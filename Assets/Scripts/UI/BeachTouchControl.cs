using UnityEngine;
using UnityEngine.EventSystems;

public enum BeachTouchAction
{
    Move,
    Look,
    Fire,
    Aim,
    Jump,
    Reload,
    Crouch,
    Run,
    Mark
}

public sealed class BeachTouchControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    [SerializeField]
    private PlayerInputRouter input;
    [SerializeField]
    private BeachTouchAction action;
    [SerializeField]
    private RectTransform stickKnob;
    [SerializeField]
    private float stickRadius = 75f;
    [SerializeField]
    private float degreesPerScreen = 160f;
    [SerializeField]
    private bool dragAim = true;
    [SerializeField]
    private RectTransform pressFace;
    [SerializeField]
    private GameObject pressedHalo;
    private int pointer = int.MinValue;
    private RectTransform rect;
    private RectTransform stickBase;
    private Vector2 stickHome;
    private Vector2 touchOrigin;
    private UnityEngine.UI.Image graphic;
    private Color restingTint;
    private bool lastActive;
    private BeachMarkTargeting markTargeting;

    public bool IsPressed => pointer != int.MinValue;

    public BeachTouchAction Action => action;

    public PlayerInputRouter InputSource => input;

    public void BindInput(PlayerInputRouter source)
    {
        Release();
        input = source;
    }

    private void Awake() => CacheStick();

    public void RefreshStickHome()
    {
        CacheStick();
        Release();
        stickRadius = stickBase != null ? stickBase.sizeDelta.x * 0.4166667f : stickRadius;
    }

    private void CacheStick()
    {
        rect = (RectTransform)transform;
        graphic = pressFace != null ? pressFace.GetComponent<UnityEngine.UI.Image>() : GetComponent<UnityEngine.UI.Image>();
        if (graphic != null)
        {
            restingTint = graphic.color;
        }

        if (stickKnob != null)
        {
            stickBase = stickKnob.parent as RectTransform;
            stickHome = stickBase.anchoredPosition;
        }
    }

    public void Configure(PlayerInputRouter source, BeachTouchAction controlAction, RectTransform knob = null)
    {
        input = source;
        action = controlAction;
        stickKnob = knob;
        CacheStick();
    }

    public void ConfigureMark(PlayerInputRouter source, BeachMarkTargeting targeting)
    {
        Release();
        Configure(source, BeachTouchAction.Mark);
        markTargeting = targeting;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (action == BeachTouchAction.Run || input == null || !input.GameplayEnabled || pointer != int.MinValue || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        pointer = eventData.pointerId;
        switch (action)
        {
            case BeachTouchAction.Mark:
                if (markTargeting == null || !markTargeting.BeginAim(GetInstanceID()))
                {
                    pointer = int.MinValue;
                    return;
                }

                break;
            case BeachTouchAction.Move:
                if (stickBase != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 center))
                {
                    touchOrigin = center;
                    float padding = stickBase.sizeDelta.x * 0.5f;
                    stickBase.anchoredPosition = new Vector2(
                        Mathf.Clamp(center.x, rect.rect.xMin + padding, rect.rect.xMax - padding),
                        Mathf.Clamp(center.y, rect.rect.yMin + padding, rect.rect.yMax - padding)
                    );
                }
                else
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out touchOrigin);
                }
                // Sprint depends on a drag from the finger's press, even when the artwork is clamped near an edge.
                input.SetMove(Vector2.zero);
                if (stickKnob != null)
                {
                    stickKnob.anchoredPosition = Vector2.zero;
                }

                break;
            case BeachTouchAction.Fire:
                input.SetFire(true, GetInstanceID());
                break;
            case BeachTouchAction.Aim:
                input.ToggleAim();
                break;
            case BeachTouchAction.Jump:
                input.QueueJump();
                break;
            case BeachTouchAction.Reload:
                input.QueueReload();
                break;
            case BeachTouchAction.Crouch:
                input.SetCrouch(true);
                break;
        }

        RefreshPressedVisual();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != pointer || input == null || !input.GameplayEnabled) return;
        if (action == BeachTouchAction.Move)
        {
            UpdateStick(eventData);
        }
        else if (action == BeachTouchAction.Look || action == BeachTouchAction.Mark && markTargeting != null && markTargeting.IsAiming || action == BeachTouchAction.Fire && dragAim)
        {
            input.AddLook(BeachTouchMath.LookDelta(eventData.delta, Screen.width, Screen.height, degreesPerScreen));
        }
    }

    private void UpdateStick(PointerEventData eventData)
    {
        if (rect == null)
        {
            rect = (RectTransform)transform;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 local))
        {
            return;
        }

        Vector2 move = BeachTouchMath.Stick((local - touchOrigin) / Mathf.Max(1f, stickRadius));
        input.SetMove(move);
        if (stickKnob != null)
        {
            stickKnob.anchoredPosition = move * stickRadius;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != pointer) return;
        bool commit = true;
        if (action == BeachTouchAction.Mark)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.fingerId == pointer && touch.phase == TouchPhase.Canceled)
                {
                    commit = false;
                }
            }
        }

        Release(commit);
    }

    private void Release(bool commit = false)
    {
        if (action == BeachTouchAction.Mark && markTargeting != null && pointer != int.MinValue)
        {
            if (commit)
            {
                markTargeting.ReleaseAim(GetInstanceID());
            }
            else
            {
                markTargeting.Cancel();
            }
        }

        if (input != null)
        {
            if (action == BeachTouchAction.Move)
            {
                input.SetMove(Vector2.zero);
            }

            if (action == BeachTouchAction.Fire)
            {
                input.SetFire(false, GetInstanceID());
            }

            if (action == BeachTouchAction.Crouch && pointer != int.MinValue)
            {
                input.SetCrouch(false);
            }
        }

        pointer = int.MinValue;
        if (stickKnob != null)
        {
            stickKnob.anchoredPosition = Vector2.zero;
        }

        if (stickBase != null)
        {
            stickBase.anchoredPosition = stickHome;
        }

        RefreshPressedVisual();
    }

    private void OnDisable()
    {
        Release();
        SetPressedVisual(false);
    }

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

    private void Update() => RefreshPressedVisual();

    private void RefreshPressedVisual()
    {
        if (graphic == null || input == null || action == BeachTouchAction.Move || action == BeachTouchAction.Look) return;
        // Each fire button reflects its own finger; another held fire key must not depress it.
        bool active = input.GameplayEnabled && (IsPressed || action == BeachTouchAction.Aim && input.Aim);
        if (active == lastActive) return;
        SetPressedVisual(active);
    }

    private void SetPressedVisual(bool active)
    {
        lastActive = active;
        if (graphic != null)
        {
            graphic.color = active ? new Color(1f, 0.74f, 0.28f, 1f) : restingTint;
        }

        if (pressFace != null)
        {
            pressFace.localScale = Vector3.one * (active ? 0.90f : 1f);
        }

        if (pressedHalo != null)
        {
            pressedHalo.SetActive(active);
        }
    }
}
