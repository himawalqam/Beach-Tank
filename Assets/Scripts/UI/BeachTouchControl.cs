using UnityEngine;
using UnityEngine.EventSystems;

public enum BeachTouchAction { Move, Look, Fire, Aim, Jump, Reload, Crouch, Run }

public sealed class BeachTouchControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    [SerializeField] private PlayerInputRouter input;
    [SerializeField] private BeachTouchAction action;
    [SerializeField] private RectTransform stickKnob;
    [SerializeField] private float stickRadius = 75f;
    [SerializeField] private float degreesPerScreen = 160f;
    private int pointer = int.MinValue;
    private RectTransform rect;
    private RectTransform stickBase;
    private Vector2 stickHome;
    private UnityEngine.UI.Image graphic;
    private Color restingTint;
    private bool lastActive;
    public BeachTouchAction Action => action;
    public PlayerInputRouter InputSource => input;
    public void BindInput(PlayerInputRouter source) { Release(); input = source; }

    private void Awake() => CacheStick();
    public void RefreshStickHome() { CacheStick(); Release(); stickRadius = stickBase != null ? stickBase.sizeDelta.x * 0.4166667f : stickRadius; }
    private void CacheStick()
    {
        rect = (RectTransform)transform;
        graphic = GetComponent<UnityEngine.UI.Image>();
        if (graphic != null) restingTint = graphic.color;
        if (stickKnob != null)
        {
            stickBase = stickKnob.parent as RectTransform;
            stickHome = stickBase.anchoredPosition;
        }
    }
    public void Configure(PlayerInputRouter source, BeachTouchAction controlAction, RectTransform knob = null)
    {
        input = source; action = controlAction; stickKnob = knob; CacheStick();
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;
    public void OnPointerDown(PointerEventData eventData)
    {
        if (input == null || !input.GameplayEnabled || pointer != int.MinValue || eventData.button != PointerEventData.InputButton.Left) return;
        pointer = eventData.pointerId;
        switch (action)
        {
            case BeachTouchAction.Move:
                if (stickBase != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 center))
                {
                    float padding = stickBase.sizeDelta.x * 0.5f;
                    stickBase.anchoredPosition = new Vector2(Mathf.Clamp(center.x, rect.rect.xMin + padding, rect.rect.xMax - padding),
                        Mathf.Clamp(center.y, rect.rect.yMin + padding, rect.rect.yMax - padding));
                }
                UpdateStick(eventData); break;
            case BeachTouchAction.Fire: input.SetFire(true); break;
            case BeachTouchAction.Aim: input.ToggleAim(); break;
            case BeachTouchAction.Jump: input.QueueJump(); break;
            case BeachTouchAction.Reload: input.QueueReload(); break;
            case BeachTouchAction.Crouch: input.ToggleCrouch(); break;
            case BeachTouchAction.Run: input.ToggleRun(); break;
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != pointer || input == null || !input.GameplayEnabled) return;
        if (action == BeachTouchAction.Move) UpdateStick(eventData);
        else if (action == BeachTouchAction.Look || action == BeachTouchAction.Fire)
            input.AddLook(new Vector2(eventData.delta.x / Mathf.Max(1, Screen.width),
                eventData.delta.y / Mathf.Max(1, Screen.height)) * degreesPerScreen);
    }

    private void UpdateStick(PointerEventData eventData)
    {
        if (rect == null) rect = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(stickBase != null ? stickBase : rect, eventData.position, eventData.pressEventCamera, out Vector2 local)) return;
        Vector2 move = Vector2.ClampMagnitude(local / Mathf.Max(1f, stickRadius), 1f);
        input.SetMove(move);
        if (stickKnob != null) stickKnob.anchoredPosition = move * stickRadius;
    }

    public void OnPointerUp(PointerEventData eventData) { if (eventData.pointerId == pointer) Release(); }
    private void Release()
    {
        if (input != null)
        {
            if (action == BeachTouchAction.Move) input.SetMove(Vector2.zero);
            if (action == BeachTouchAction.Fire) input.SetFire(false);
        }
        pointer = int.MinValue;
        if (stickKnob != null) stickKnob.anchoredPosition = Vector2.zero;
        if (stickBase != null) stickBase.anchoredPosition = stickHome;
    }
    private void OnDisable() => Release();
    private void OnApplicationFocus(bool focused) { if (!focused) Release(); }
    private void Update()
    {
        if (graphic == null || input == null || action == BeachTouchAction.Move || action == BeachTouchAction.Look) return;
        bool active = input.GameplayEnabled && (action == BeachTouchAction.Aim ? input.Aim
            : action == BeachTouchAction.Crouch ? input.Crouch : action == BeachTouchAction.Run ? input.Run
            : action == BeachTouchAction.Fire && input.FireHeld);
        if (active == lastActive) return;
        lastActive = active;
        graphic.color = active ? Color.Lerp(restingTint, Color.white, 0.32f) : restingTint;
    }
}
