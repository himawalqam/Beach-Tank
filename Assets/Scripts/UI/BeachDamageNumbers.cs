using System.Globalization;
using TMPro;
using UnityEngine;

/// <summary>
/// Actual HP loss follows the battle HUD lifetime; hits reuse a fixed set of labels.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachDamageNumbers : MonoBehaviour
{
    private const int PoolSize = 32;
    private const float Duration = 0.82f;
    private const float LaunchSpeed = 150f;
    private const float Gravity = 520f;
    private static readonly Color Gold = new Color32(232, 199, 122, 255);
    private static readonly Color Ricochet = new Color32(104, 246, 223, 255);

    private sealed class Number
    {
        public TextMeshProUGUI label;
        public RectTransform rect;
        public Transform target;
        public Vector3 position;
        public Vector3 sightPoint;
        public Vector2 velocity;
        public float age;
        public float spin;
        public Color color;
        public float size;
        public bool active;
    }

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private Number[] numbers;
    private BeachRunController owner;
    private RectTransform area;
    private Canvas canvas;
    private Camera worldCamera;
    private Material outline;
    private int next;

    public static BeachDamageNumbers Attach(Transform hud, BeachRunController controller)
    {
        if (hud == null || controller == null) return null;
        var existing = hud.GetComponentInChildren<BeachDamageNumbers>(true);
        if (existing != null) return existing;
        var screen = hud.GetComponentInParent<Canvas>();
        if (screen == null || screen.renderMode == RenderMode.WorldSpace) return null;
        TextMeshProUGUI source = null;
        foreach (var label in screen.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (label.font == null) continue;
            source = label;
            break;
        }

        if (source == null) return null;
        var go = new GameObject("DamageNumbers", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(hud, false);
        var presenter = go.AddComponent<BeachDamageNumbers>();
        presenter.Initialize(controller, screen, source);
        return presenter;
    }

    private void Initialize(BeachRunController controller, Canvas screen, TextMeshProUGUI source)
    {
        owner = controller;
        canvas = screen;
        area = (RectTransform)transform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = area.offsetMax = Vector2.zero;
        area.pivot = new Vector2(0.5f, 0.5f);
        var group = GetComponent<CanvasGroup>();
        group.interactable = group.blocksRaycasts = false;

        // A single owned SDF material gives every pooled label the existing dark-sea outline.
        outline = new Material(source.fontSharedMaterial != null ? source.fontSharedMaterial : source.font.material);
        outline.name = "DamageNumbersOutline";
        outline.EnableKeyword("OUTLINE_ON");
        if (outline.HasProperty(ShaderUtilities.ID_OutlineColor)) outline.SetColor(ShaderUtilities.ID_OutlineColor, BeachBreezeSkin.Ink);
        if (outline.HasProperty(ShaderUtilities.ID_OutlineWidth)) outline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.18f);
        numbers = new Number[PoolSize];
        for (int i = 0; i < numbers.Length; i++)
        {
            var go = new GameObject("Damage" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(area, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = source.font;
            label.fontSharedMaterial = outline;
            label.fontSize = 34f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.richText = false;
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Overflow;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(220f, 64f);
            numbers[i] = new Number { label = label, rect = rect };
            go.SetActive(false);
        }

        if (isActiveAndEnabled) Subscribe();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void Subscribe()
    {
        if (owner == null || numbers == null) return;
        Health.DamageApplied -= ShowDamage;
        Health.DamageApplied += ShowDamage;
    }

    private void ShowDamage(Health health, float loss)
    {
        if (owner == null || owner.Run.Phase != BeachRunPhase.Combat || health == null || loss <= 0f) return;
        var boss = health.GetComponent<BeachBossController>();
        var objective = health.GetComponent<BeachCombatTarget>();
        var elite = health.GetComponentInParent<BeachEliteController>();
        bool eliteNode = elite != null && elite.NodeHealth == health;
        if (boss == null && health.GetComponent<EnemyAI>() == null && !eliteNode && (objective == null || objective.Friendly)) return;
        if (health.gameObject.scene != owner.gameObject.scene) return;
        var target = health.transform;
        var body = health.GetComponent<Collider>();
        Vector3 sightPoint = body != null ? body.bounds.center : target.position + Vector3.up;
        Vector3 position = body != null ? body.bounds.center + Vector3.up * (body.bounds.extents.y + 0.15f) : target.position + Vector3.up * 1.6f;
        Vector2 local;
        if (!TryProject(position, sightPoint, target, out local)) return;
        var number = numbers[next];
        next = (next + 1) % numbers.Length;
        number.target = target;
        number.position = position;
        number.sightPoint = sightPoint;
        number.age = 0f;
        // Deterministic alternating arcs keep rapid pellets legible without changing gameplay RNG.
        float side = next % 2 == 0 ? -1f : 1f;
        var impact = health.ActiveImpact;
        bool ricochet = impact.Ricochet && !impact.ShieldContact;
        bool heavy = !impact.ShieldContact && (impact.Kind == BeachImpactKind.Heavy || impact.Kind == BeachImpactKind.Blast);
        float emphasis = impact.Critical ? 1.4f : ricochet ? 1.2f : heavy ? 1.25f : 1f;
        number.velocity = new Vector2(side * (24f + next % 3 * 10f), LaunchSpeed * Mathf.Lerp(1f, emphasis, 0.75f));
        number.spin = side * 12f;
        number.color = impact.Critical || heavy ? Gold : ricochet ? Ricochet : boss != null ? Gold : BeachBreezeSkin.Text;
        number.size = emphasis;
        number.active = true;
        number.label.text = "-" + loss.ToString(loss < 0.01f ? "G3" : "0.##", CultureInfo.InvariantCulture);
        number.label.color = number.color;
        number.rect.anchoredPosition = local;
        number.rect.localRotation = Quaternion.Euler(0f, 0f, -side * 4f);
        number.rect.localScale = Vector3.one * (0.8f * number.size);
        number.rect.SetAsLastSibling();
        number.label.gameObject.SetActive(true);
    }

    private bool TryProject(Vector3 position, Vector3 sightPoint, Transform target, out Vector2 local)
    {
        local = Vector2.zero;
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        if (worldCamera == null) return false;
        Vector3 viewport = worldCamera.WorldToViewportPoint(position);
        if (viewport.z <= worldCamera.nearClipPlane || viewport.z > worldCamera.farClipPlane || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) return false;
        Vector3 delta = sightPoint - worldCamera.transform.position;
        float distance = delta.magnitude;
        int count = Physics.RaycastNonAlloc(worldCamera.transform.position, delta.normalized, hits, Mathf.Max(0f, distance - 0.05f), worldCamera.cullingMask & Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        // A saturated unordered buffer may contain an unseen wall, so hide conservatively.
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i].collider;
            if (hit == null || target != null && hit.transform.IsChildOf(target) || hit.transform.IsChildOf(worldCamera.transform)) continue;
            if (hit.GetComponentInParent<PlayerController>() != null) continue;
            return false;
        }

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(area, worldCamera.WorldToScreenPoint(position),
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out local) && area.rect.Contains(local);
    }

    private void LateUpdate()
    {
        Tick(Time.deltaTime);
    }

    private void Tick(float delta)
    {
        if (numbers == null) return;
        if (owner == null || owner.Run.Phase != BeachRunPhase.Combat)
        {
            Clear();
            return;
        }

        for (int i = 0; i < numbers.Length; i++)
        {
            var number = numbers[i];
            if (!number.active) continue;
            number.age += Mathf.Max(0f, delta);
            Vector2 local;
            if (number.age >= Duration || !TryProject(number.position, number.sightPoint, number.target, out local))
            {
                Release(number);
                continue;
            }

            float age = number.age;
            number.rect.anchoredPosition = local + number.velocity * age + Vector2.down * (0.5f * Gravity * age * age);
            number.rect.localRotation = Quaternion.Euler(0f, 0f, number.spin * (age - 0.33f));
            float scale = age < 0.08f ? Mathf.Lerp(0.8f, 1.08f, age / 0.08f) : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((age - 0.08f) / 0.12f));
            number.rect.localScale = Vector3.one * (scale * number.size);
            var color = number.color;
            color.a *= 1f - Mathf.Clamp01((age - 0.4f) / (Duration - 0.4f));
            number.label.color = color;
        }
    }

    private static void Release(Number number)
    {
        number.active = false;
        number.target = null;
        number.label.gameObject.SetActive(false);
    }

    private void Clear()
    {
        if (numbers == null) return;
        for (int i = 0; i < numbers.Length; i++) Release(numbers[i]);
        next = 0;
    }

    private void OnDisable()
    {
        Health.DamageApplied -= ShowDamage;
        Clear();
    }

    private void OnDestroy()
    {
        Health.DamageApplied -= ShowDamage;
        if (outline == null) return;
        if (Application.isPlaying) Destroy(outline);
        else DestroyImmediate(outline);
    }
}
