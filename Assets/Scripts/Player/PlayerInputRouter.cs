using UnityEngine;

/// <summary>One command snapshot shared by locomotion, camera and combat. Touch never synthesizes gun clicks.</summary>
[DefaultExecutionOrder(-100)]
public sealed class PlayerInputRouter : MonoBehaviour
{
    [SerializeField] private KeyCode runKey = KeyCode.LeftShift;
    [SerializeField] private KeyCode jumpKey = KeyCode.Space;
    [SerializeField] private KeyCode crouchKey = KeyCode.LeftControl;
    [SerializeField] private KeyCode aimKey = KeyCode.Mouse1;
    [SerializeField] private KeyCode fireKey = KeyCode.Mouse0;
    [SerializeField] private KeyCode reloadKey = KeyCode.R;
    [SerializeField] private KeyCode switchModeKey = KeyCode.B;
    private Vector2 touchMove, touchLook;
    private bool touchFire, touchAim, touchCrouch, touchRun, jumpQueued, reloadQueued;
    private bool waitForMouseRelease;
    private bool previousMouseSimulation;
    public bool GameplayEnabled { get; private set; }
    public bool TouchPreview { get; private set; }
    public bool UsesTouch => Application.isMobilePlatform || TouchPreview || Input.touchCount > 0;
    public Vector2 Move { get; private set; }
    public Vector2 LookDegrees { get; private set; }
    public bool FireHeld { get; private set; }
    public bool FirePressed { get; private set; }
    public bool FireReleased { get; private set; }
    public bool Aim { get; private set; }
    public bool Crouch { get; private set; }
    public bool Run { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool ReloadPressed { get; private set; }
    public bool ModePressed { get; private set; }

    private void Awake()
    {
        previousMouseSimulation = Input.simulateMouseWithTouches;
        Input.simulateMouseWithTouches = false;
    }

    private void Update()
    {
        if (Application.isEditor && GameplayEnabled && Input.GetKeyDown(KeyCode.F1))
        {
            TouchPreview = !TouchPreview;
            ClearTouch();
            ApplyCursor();
            waitForMouseRelease = true;
        }
        Sample();
    }

    public void SetGameplayEnabled(bool value)
    {
        GameplayEnabled = value;
        ClearTouch();
        ClearSnapshot();
        waitForMouseRelease = true; // A Start/Resume button press must never become a gunshot.
        ApplyCursor();
    }

    public void SetMove(Vector2 value) { if (GameplayEnabled) touchMove = Vector2.ClampMagnitude(value, 1f); }
    public void AddLook(Vector2 degrees) { if (GameplayEnabled) touchLook += degrees; }
    public void SetFire(bool value) { touchFire = GameplayEnabled && value; }
    public void ToggleAim() { if (GameplayEnabled) touchAim = !touchAim; }
    public void ToggleCrouch() { if (GameplayEnabled) touchCrouch = !touchCrouch; }
    public void ToggleRun() { if (GameplayEnabled) touchRun = !touchRun; }
    public void QueueJump() { if (GameplayEnabled) jumpQueued = true; }
    public void QueueReload() { if (GameplayEnabled) reloadQueued = true; }

    public void Sample()
    {
        if (!GameplayEnabled) { ClearSnapshot(); return; }
        bool keyboard = Application.isEditor || !Application.isMobilePlatform;
        bool mouse = keyboard && !UsesTouch && Cursor.lockState == CursorLockMode.Locked;
        if (!Input.GetKey(fireKey)) waitForMouseRelease = false;
        Vector2 keyboardMove = keyboard ? new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) : Vector2.zero;
        Move = Vector2.ClampMagnitude(keyboardMove + touchMove, 1f);
        LookDegrees = touchLook;
        touchLook = Vector2.zero;
        // Mouse sensitivity remains on CameraFollow; touch deltas are already expressed in degrees.
        bool fire = touchFire || (mouse && !waitForMouseRelease && Input.GetKey(fireKey));
        FirePressed = fire && !FireHeld;
        FireReleased = !fire && FireHeld;
        FireHeld = fire;
        Aim = touchAim || (mouse && Input.GetKey(aimKey));
        Crouch = touchCrouch || (keyboard && Input.GetKey(crouchKey));
        Run = touchRun || (keyboard && Input.GetKey(runKey));
        JumpPressed = jumpQueued || (keyboard && Input.GetKeyDown(jumpKey));
        ReloadPressed = reloadQueued || (keyboard && Input.GetKeyDown(reloadKey));
        ModePressed = keyboard && Input.GetKeyDown(switchModeKey);
        jumpQueued = reloadQueued = false;
    }

    private void ClearSnapshot()
    {
        Move = LookDegrees = Vector2.zero;
        FireHeld = FirePressed = FireReleased = Aim = Crouch = Run = JumpPressed = ReloadPressed = ModePressed = false;
    }

    private void ClearTouch()
    {
        touchMove = touchLook = Vector2.zero;
        touchFire = touchAim = touchCrouch = touchRun = jumpQueued = reloadQueued = false;
    }

    private void ApplyCursor()
    {
        bool locked = GameplayEnabled && !Application.isMobilePlatform && !TouchPreview;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) { ClearTouch(); ClearSnapshot(); waitForMouseRelease = true; }
        else ApplyCursor();
    }

    private void OnDisable() { ClearTouch(); ClearSnapshot(); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    private void OnDestroy() { Input.simulateMouseWithTouches = previousMouseSimulation; }
}
