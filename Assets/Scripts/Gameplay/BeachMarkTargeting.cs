using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ryan's held targeting owns slow motion until release or interruption.
/// </summary>
public sealed class BeachMarkTargeting : MonoBehaviour
{
    public const float SlowScale = 0.1f;
    private BeachAdventure adventure;
    private PlayerInputRouter input;
    private PlayerCombat combat;
    private BeachCharacterSkillRuntime skills;
    private Camera aimCamera;
    private int aimOwner;
    private float previousScale;
    private float previousFixedStep;
    private float appliedScale;
    private float appliedFixedStep;
    private readonly HitscanWeapon query = new HitscanWeapon();
    private RectTransform overlay;
    private RectTransform marker;
    private TextMeshProUGUI hint;
    private Canvas canvas;
    private Image[] corners;
    private bool shownTarget;

    public bool IsAiming { get; private set; }
    public Health Target { get; private set; }

    public void Configure(
        BeachAdventure source,
        PlayerInputRouter controls,
        PlayerCombat weapon,
        BeachCharacterSkillRuntime runtime,
        TextMeshProUGUI template
    )
    {
        Cancel();
        adventure = source;
        input = controls;
        combat = weapon;
        skills = runtime;
        enabled = adventure.Skill == BeachCharacterSkill.Mark;
        if (!enabled) return;
        aimCamera = combat.AimCamera;
        if (overlay == null && combat.Crosshair != null)
        {
            CreateOverlay(combat.Crosshair, template);
        }
    }

    public bool BeginAim(int owner)
    {
        if (IsAiming || !isActiveAndEnabled || adventure == null || !adventure.CanAimMark) return false;
        if (aimCamera == null)
        {
            aimCamera = combat.AimCamera;
        }

        if (aimCamera == null) return false;
        previousScale = Time.timeScale;
        previousFixedStep = Time.fixedDeltaTime;
        appliedScale = Mathf.Min(previousScale, SlowScale);
        appliedFixedStep = previousFixedStep * appliedScale / previousScale;
        aimOwner = owner;
        IsAiming = true;
        combat.SuspendShooting();
        input.SetSkillTargeting(true);
        Time.timeScale = appliedScale;
        Time.fixedDeltaTime = appliedFixedStep;
        if (overlay != null)
        {
            overlay.gameObject.SetActive(true);
        }

        RefreshTarget();
        return true;
    }

    public bool ReleaseAim(int owner)
    {
        if (!IsAiming || aimOwner != owner) return false;
        bool allowed = adventure != null && adventure.CanAimMark && input.SkillTargeting;
        if (allowed)
        {
            RefreshTarget();
        }

        var selected = allowed ? Target : null;
        Cancel();
        return selected != null && adventure.ReleaseMark(selected);
    }

    public void Cancel()
    {
        if (!IsAiming) return;
        IsAiming = false;
        Target = null;
        if (input != null)
        {
            input.SetSkillTargeting(false);
        }
        // A pause or another time owner must never be resumed by releasing the finger.
        if (Mathf.Approximately(Time.timeScale, appliedScale))
        {
            Time.timeScale = previousScale;
        }

        if (Mathf.Approximately(Time.fixedDeltaTime, appliedFixedStep))
        {
            Time.fixedDeltaTime = previousFixedStep;
        }

        if (overlay != null)
        {
            overlay.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (adventure == null) return;
        if (Input.GetKeyDown(KeyCode.F))
        {
            BeginAim(0);
        }

        if (Input.GetKeyUp(KeyCode.F))
        {
            ReleaseAim(0);
        }
    }

    private void LateUpdate()
    {
        if (!IsAiming) return;
        if (!adventure.CanAimMark || !input.SkillTargeting || aimCamera == null || !Mathf.Approximately(Time.timeScale, appliedScale))
        {
            Cancel();
            return;
        }

        RefreshTarget();
    }

    public void RefreshTarget()
    {
        if (!IsAiming || aimCamera == null) return;
        Vector2 center = aimCamera.pixelRect.center;
        float radius = Mathf.Clamp(Mathf.Min(aimCamera.pixelWidth, aimCamera.pixelHeight) * 0.12f, 48f, 120f);
        float best = radius * radius;
        Health selected = null;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.gameObject.scene != skills.gameObject.scene || enemy.State == EnemyAI.AIState.Dead)
            {
                continue;
            }

            var hp = enemy.GetComponent<Health>();
            if (hp == null || hp.IsDead) continue;
            Vector3 point = BeachCharacterSkillRuntime.MarkPoint(hp);
            Vector3 screen = aimCamera.WorldToScreenPoint(point);
            if (screen.z <= aimCamera.nearClipPlane || !aimCamera.pixelRect.Contains(new Vector2(screen.x, screen.y))) continue;
            float score = (new Vector2(screen.x, screen.y) - center).sqrMagnitude;
            if (hp == Target)
            {
                score *= 0.85f;
            }

            if (score > best || !skills.CanMarkTarget(hp)) continue;
            Vector3 delta = point - aimCamera.transform.position;
            RaycastHit hit;
            if (query.TryGetHit(
                new Ray(aimCamera.transform.position, delta.normalized),
                delta.magnitude + 0.1f,
                Physics.DefaultRaycastLayers,
                skills.transform,
                out hit
            ) && !hit.collider.transform.IsChildOf(enemy.transform))
            {
                continue;
            }

            best = score;
            selected = hp;
        }

        Target = selected;
        UpdateOverlay();
    }

    private void CreateOverlay(RectTransform crosshair, TextMeshProUGUI template)
    {
        canvas = crosshair.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        overlay = new GameObject("RyanMarkAim", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        overlay.SetParent(crosshair.parent, false);
        BeachUILayout.Region(overlay, Vector2.zero, Vector2.one);
        var group = overlay.GetComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        marker = new GameObject("TargetBrackets", typeof(RectTransform)).GetComponent<RectTransform>();
        marker.SetParent(overlay, false);
        marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = new Vector2(72f, 72f);
        corners = new Image[8];
        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = new Vector2(i % 2, i / 2);
            for (int j = 0; j < 2; j++)
            {
                var line = new GameObject("Bracket", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                line.transform.SetParent(marker, false);
                line.raycastTarget = false;
                var rect = line.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = corner;
                rect.sizeDelta = j == 0 ? new Vector2(18f, 3f) : new Vector2(3f, 18f);
                corners[i * 2 + j] = line;
            }
        }

        hint = new GameObject("AimHint", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        hint.transform.SetParent(overlay, false);
        if (template != null)
        {
            hint.font = template.font;
            hint.fontSharedMaterial = template.fontSharedMaterial;
        }

        hint.raycastTarget = false;
        hint.alignment = TextAlignmentOptions.Center;
        hint.enableWordWrapping = true;
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 16f;
        hint.fontSizeMax = 24f;
        hint.fontSize = 24f;
        hint.rectTransform.anchorMin = new Vector2(0.15f, 0.5f);
        hint.rectTransform.anchorMax = new Vector2(0.85f, 0.5f);
        hint.rectTransform.sizeDelta = new Vector2(0f, 64f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, -100f);
        overlay.gameObject.SetActive(false);
    }

    private void UpdateOverlay()
    {
        if (overlay == null) return;
        Vector3 screen = Target != null ? aimCamera.WorldToScreenPoint(BeachCharacterSkillRuntime.MarkPoint(Target)) : (Vector3)aimCamera.pixelRect.center;
        Vector2 point;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            overlay,
            screen,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
            out point
        ))
        {
            marker.anchoredPosition = point;
        }

        bool selected = Target != null;
        if (!string.IsNullOrEmpty(hint.text) && shownTarget == selected) return;
        shownTarget = selected;
        Color tint = selected ? new Color(1f, 0.72f, 0.25f) : new Color(0.4f, 0.9f, 1f);
        foreach (var line in corners)
        {
            line.color = tint;
        }

        hint.color = tint;
        hint.text = selected ? "慢速锁定 · 松手标记" : "慢速锁定 · 滑动瞄准\n无目标松手取消";
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            Cancel();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            Cancel();
        }
    }

    private void OnDisable() => Cancel();

    private void OnDestroy()
    {
        Cancel();
        if (overlay == null) return;
        if (Application.isPlaying)
        {
            Destroy(overlay.gameObject);
        }
        else
        {
            DestroyImmediate(overlay.gameObject);
        }
    }
}
