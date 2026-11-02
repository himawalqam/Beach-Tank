using TMPro;
using UnityEngine;

/// <summary>Real combat-objective health, visible state and a friendly-fire classification.</summary>
[DisallowMultipleComponent]
public sealed class BeachCombatTarget : MonoBehaviour
{
    private Health health;
    private LineRenderer bar;
    private TextMeshPro label;
    private Camera view;
    private string title;
    private string state;
    private float halfWidth;
    private float barHeight;
    private Renderer[] bodyRenderers;
    private MaterialPropertyBlock tint;
    private Color? currentColor;
    private string feedback;
    private float feedbackRemaining;
    private float attackedRemaining;

    public bool Friendly { get; private set; }
    public Health Health => health;
    public string Title => (Friendly ? "[友方] " : "[敌方] ") + title;
    public string State => feedbackRemaining > 0f ? feedback : state;
    public bool UnderAttack => attackedRemaining > 0f;

    public void Initialize(Health target, bool friendly, string name, Material material, TMP_FontAsset font)
    {
        health = target;
        Friendly = friendly;
        title = name;
        bodyRenderers = GetComponentsInChildren<Renderer>();
        tint = new MaterialPropertyBlock();
        var collider = GetComponent<Collider>();
        Bounds bounds = collider != null ? collider.bounds : new Bounds(transform.position + Vector3.up, Vector3.one * 2f);
        halfWidth = Mathf.Clamp(bounds.extents.x, 0.65f, 1.6f);
        barHeight = bounds.max.y - transform.position.y + 0.35f;
        if (material != null)
        {
            var line = new GameObject("目标耐久");
            line.transform.SetParent(transform, false);
            bar = line.AddComponent<LineRenderer>();
            bar.sharedMaterial = material;
            bar.positionCount = 2;
            bar.widthMultiplier = 0.12f;
            bar.useWorldSpace = false;
            bar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (font != null)
        {
            var text = new GameObject("目标状态");
            text.transform.SetParent(transform, false);
            text.transform.localPosition = Vector3.up * (barHeight + 0.65f);
            label = text.AddComponent<TextMeshPro>();
            label.font = font;
            label.fontSize = 1.9f;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.rectTransform.sizeDelta = new Vector2(12f, 2.5f);
            label.color = friendly ? new Color(0.55f, 1f, 0.95f) : new Color(1f, 0.82f, 0.35f);
        }
        health.OnHealthChanged += RefreshHealth;
        health.OnTakeDamageEvent += OnDamage;
        SetState("");
        RefreshHealth(1f);
    }

    public void SetState(string value)
    {
        if (state == value) return;
        state = value;
        RefreshLabel();
    }

    public void SetColor(Color color)
    {
        if (currentColor.HasValue && currentColor.Value == color) return;
        currentColor = color;
        if (bar != null) bar.startColor = bar.endColor = color;
        if (label != null) label.color = color;
        // The hittable model itself communicates the window, alongside its label.
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            Renderer body = bodyRenderers[i];
            if (body == null || body is LineRenderer || body.GetComponent<TMP_Text>() != null) continue;
            body.GetPropertyBlock(tint);
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            tint.SetColor("_EmissionColor", color * 0.35f);
            body.SetPropertyBlock(tint);
        }
    }

    public void ShowFeedback(string value)
    {
        feedback = value;
        feedbackRemaining = 2f;
        RefreshLabel();
    }

    public void ClearFeedback()
    {
        feedbackRemaining = 0f;
        RefreshLabel();
    }

    // Driven by the owning mission clock, so pause freezes transient feedback too.
    public void Tick(float delta)
    {
        bool wasVisible = feedbackRemaining > 0f;
        feedbackRemaining = Mathf.Max(0f, feedbackRemaining - delta);
        attackedRemaining = Mathf.Max(0f, attackedRemaining - delta);
        if (wasVisible && feedbackRemaining == 0f) RefreshLabel();
    }

    private void OnDamage(float amount)
    {
        attackedRemaining = 2f;
    }

    private void RefreshHealth(float fraction)
    {
        if (bar != null)
        {
            bar.SetPosition(0, new Vector3(-halfWidth, barHeight, 0f));
            bar.SetPosition(1, new Vector3(-halfWidth + halfWidth * 2f * Mathf.Clamp01(fraction), barHeight, 0f));
            Color color = currentColor ?? (Friendly ? new Color(0.25f, 0.95f, 0.85f) : new Color(1f, 0.7f, 0.2f));
            bar.startColor = bar.endColor = color;
        }
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (label == null || health == null) return;
        label.text = Title + "  " + Mathf.CeilToInt(health.CurrentHealth) + (string.IsNullOrEmpty(State) ? "" : "\n" + State);
    }

    private void LateUpdate()
    {
        if (label == null) return;
        if (view == null || !view.isActiveAndEnabled) view = Camera.main;
        if (view == null) return;
        label.transform.rotation = view.transform.rotation;
        if (bar != null) bar.transform.rotation = view.transform.rotation;
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnHealthChanged -= RefreshHealth;
            health.OnTakeDamageEvent -= OnDamage;
        }
    }
}
