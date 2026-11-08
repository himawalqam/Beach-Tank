using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>One scene-local volume and one overlay, reused for every highlight.</summary>
public sealed class BeachHighlightPresentation : MonoBehaviour
{
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int SweepId = Shader.PropertyToID("_Sweep");
    private static readonly int TintId = Shader.PropertyToID("_Accent");
    private GameObject root;
    private Volume volume;
    private VolumeProfile profile;
    private Canvas canvas;
    private CanvasGroup banner;
    private RectTransform bannerRect;
    private TMP_Text title;
    private TMP_Text detail;
    private Image rule;
    private Material edges;
    private Color accent;
    private float age;
    private float weight;
    private BeachHighlightCue tier;

    public static Color Tint(BeachHighlightCue cue) => cue == BeachHighlightCue.Rampage
        ? new Color(1f, 0.63f, 0.24f) : cue == BeachHighlightCue.TripleKill
        ? new Color(0.41f, 0.92f, 1f) : new Color(0.83f, 0.99f, 1f);

    public void Prepare(Camera camera)
    {
        if (root == null) Build(camera);
    }

    public void Pulse(BeachHighlightCue cue, Camera camera)
    {
        Prepare(camera);
        canvas.enabled = true;
        accent = Tint(cue);
        title.text = cue == BeachHighlightCue.Rampage ? "RAMPAGE" : cue == BeachHighlightCue.TripleKill ? "TRIPLE KILL" : "PERFECT SHOT";
        detail.text = cue == BeachHighlightCue.Rampage ? "05  /  KILL CHAIN" : cue == BeachHighlightCue.TripleKill
            ? "03  /  KILL CHAIN" : "01  /  FULL CHARGE";
        rule.color = detail.color = accent;
        if (edges != null) edges.SetColor(TintId, accent);
        age = 0f;
    }

    public void SetTier(BeachHighlightCue value) => tier = value;

    public void Clear()
    {
        tier = BeachHighlightCue.None;
        age = 3f;
        weight = 0f;
        if (volume != null) volume.weight = 0f;
        if (canvas != null) canvas.enabled = false;
    }

    private void LateUpdate()
    {
        if (canvas == null || !canvas.enabled) return;
        age += Time.deltaTime;
        float target = tier == BeachHighlightCue.Rampage ? 1f : 0f;
        weight = Mathf.MoveTowards(weight, target, Time.deltaTime * (target > weight ? 3.2f : 1.65f));
        if (volume != null) volume.weight = weight;

        float enter = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.14f));
        float leave = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1.65f - age) / 0.32f));
        banner.alpha = enter * leave;
        bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-15f, 0f, enter));
        bannerRect.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, enter);
        if (edges != null)
        {
            float pulse = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - age / 0.8f));
            edges.SetFloat(StrengthId, Mathf.Max(weight * 0.53f, pulse * 0.56f));
            edges.SetFloat(SweepId, age);
        }

        if (weight <= 0f && target <= 0f && age >= 1.65f) canvas.enabled = false;
    }

    private void Build(Camera camera)
    {
        root = new GameObject("Combat Highlight Feedback");
        root.transform.SetParent(transform, false);
        if (camera != null && camera.TryGetComponent(out UniversalAdditionalCameraData data) && data.renderPostProcessing
            && (data.volumeLayerMask.value & 1) != 0)
        {
            volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 18f;
            volume.weight = 0f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            var grade = profile.Add<ColorAdjustments>();
            grade.postExposure.Override(-0.29f);
            grade.contrast.Override(13f);
            grade.saturation.Override(-14f);
            var split = profile.Add<SplitToning>();
            split.shadows.Override(new Color(0.37f, 0.49f, 0.62f));
            split.highlights.Override(new Color(0.59f, 0.52f, 0.41f));
            split.balance.Override(-6f);
            var vignette = profile.Add<Vignette>();
            vignette.color.Override(new Color(0.015f, 0.045f, 0.11f));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.55f);
        }

        var overlay = new GameObject("Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        overlay.transform.SetParent(root.transform, false);
        canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.55f;
        var shader = Resources.Load<Shader>("BeachCombat/Highlights/HighlightEdges");
        if (shader != null && shader.isSupported)
        {
            edges = new Material(shader);
            var frame = Rect("Ion edge sweep", overlay.transform);
            frame.anchorMax = Vector2.one;
            frame.offsetMin = frame.offsetMax = Vector2.zero;
            var image = frame.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.material = edges;
        }

        bannerRect = Rect("Callout", overlay.transform);
        bannerRect.anchorMin = bannerRect.anchorMax = new Vector2(0.5f, 0.74f);
        bannerRect.sizeDelta = new Vector2(355f, 83f);
        banner = bannerRect.gameObject.AddComponent<CanvasGroup>();
        banner.blocksRaycasts = false;
        banner.interactable = false;
        banner.alpha = 0f;
        Bar("Callout shade", bannerRect, Vector2.zero, new Vector2(355f, 83f), new Color(0.025f, 0.07f, 0.11f, 0.68f));
        var bevel = new Color(0.56f, 0.76f, 0.85f, 0.62f);
        Bar("Port mark", bannerRect, new Vector2(-176f, 20f), new Vector2(2f, 28f), bevel);
        Bar("Starboard mark", bannerRect, new Vector2(176f, -20f), new Vector2(2f, 28f), bevel);
        rule = Bar("Signal", bannerRect, new Vector2(0f, -19f), new Vector2(64f, 2f), Color.white);
        title = Label("Title", bannerRect, 42f, 16f, Color.white, FontStyles.Bold | FontStyles.Italic);
        detail = Label("Detail", bannerRect, 15f, -34f, Color.white, FontStyles.Bold);
        title.characterSpacing = 4f;
        detail.characterSpacing = 6f;
        canvas.enabled = false;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return (RectTransform)child.transform;
    }

    private static Image Bar(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var rect = Rect(name, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Label(string name, Transform parent, float size, float y, Color color, FontStyles style)
    {
        var rect = Rect(name, parent);
        rect.sizeDelta = new Vector2(350f, 55f);
        rect.anchoredPosition = new Vector2(0f, y);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        text.color = color;
        var shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.015f, 0.045f, 0.09f, 0.9f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private void OnDisable() => Clear();

    private void OnDestroy()
    {
        if (edges != null) Destroy(edges);
        if (profile != null)
        {
            foreach (var effect in profile.components) Destroy(effect);
            Destroy(profile);
        }
        if (root != null) Destroy(root);
    }
}
