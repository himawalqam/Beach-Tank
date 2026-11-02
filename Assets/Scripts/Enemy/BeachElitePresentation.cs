using TMPro;
using UnityEngine;

/// <summary>Readable specialist identity and counterplay, derived from the existing combat state.</summary>
[DisallowMultipleComponent]
public sealed class BeachElitePresentation : MonoBehaviour
{
    private BeachEliteController elite;
    private BeachEnemyArchetype archetype;
    private Health health;
    private TextMeshPro label;
    private Camera view;
    private float nextRefresh;
    private string previousText;

    public string Status
    {
        get
        {
            if (elite == null || archetype == null) return "";
            if (archetype.Kind == BeachEnemyKind.ConduitWarden)
            {
                if (elite.NodeHealth != null && elite.NodeHealth.IsDead) return "导能核已破 · 集火本体";
                return elite.SupportCount > 0 ? "减伤连接 ×" + elite.SupportCount + " · 射击蓝核" : "减伤支援 · 优先击破蓝核";
            }
            if (archetype.Kind == BeachEnemyKind.SiegeBomber)
            {
                return elite.Phase == BeachEliteCycle.Windup ? "炮击锁定 · 离开红圈"
                    : elite.Phase == BeachEliteCycle.Recovery ? "炮击冷却 · 接近反击" : "优先轰击设施 · 留意落点";
            }
            return elite.Phase == BeachEliteCycle.Windup ? "即将潜地 · 避开落点"
                : elite.Phase == BeachEliteCycle.Travelling ? "地下突进 · 离开红圈"
                : elite.Phase == BeachEliteCycle.Recovery ? "潜地冷却 · 趁机攻击" : "潜地近身 · 留意地面";
        }
    }

    private void OnEnable()
    {
        elite = GetComponent<BeachEliteController>();
        archetype = GetComponent<BeachEnemyArchetype>();
        health = GetComponent<Health>();
        view = Camera.main;
        nextRefresh = 0f;
        previousText = null;
        if (label != null) label.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (view == null) view = Camera.main;
        if (view == null || elite == null || archetype == null) return;
        if (label != null) label.transform.rotation = view.transform.rotation;
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.2f;
        Refresh();
    }

    public void Refresh()
    {
        if (elite == null) elite = GetComponent<BeachEliteController>();
        if (archetype == null) archetype = GetComponent<BeachEnemyArchetype>();
        if (health == null) health = GetComponent<Health>();
        if (elite == null || archetype == null) return;
        if (label == null) CreateLabel();
        bool visible = health != null && !health.IsDead && elite.Phase != BeachEliteCycle.Travelling;
        if (view != null)
        {
            Vector3 delta = transform.position - view.transform.position;
            visible &= delta.sqrMagnitude < 2025f && Vector3.Dot(view.transform.forward, delta) > 0f;
            label.transform.rotation = view.transform.rotation;
        }
        label.gameObject.SetActive(visible);
        string text = "敌方 · " + archetype.Title + "\n" + Status;
        if (text == previousText) return;
        previousText = text;
        label.text = text;
    }

    private void CreateLabel()
    {
        var host = new GameObject("Specialist capability label");
        host.transform.SetParent(transform, false);
        float height = 2f;
        var model = transform.Find("SpecialistModel");
        if (model != null)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                height = Mathf.Max(height, renderer.bounds.max.y - transform.position.y + 0.5f);
            }
        }
        host.transform.localPosition = Vector3.up * height;
        label = host.AddComponent<TextMeshPro>();
        var font = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        if (font != null) label.font = font;
        label.fontSize = 1.1f;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new Vector2(15f, 2.5f);
        label.color = archetype.Kind == BeachEnemyKind.ConduitWarden ? new Color(0.4f, 0.95f, 1f)
            : archetype.Kind == BeachEnemyKind.SiegeBomber ? new Color(1f, 0.72f, 0.3f) : new Color(1f, 0.55f, 0.55f);
        label.outlineWidth = 0.17f;
        label.outlineColor = new Color32(14, 29, 36, 255);
        label.enableWordWrapping = false;
        label.raycastTarget = false;
    }

    private void OnDisable()
    {
        if (label != null) label.gameObject.SetActive(false);
    }
}
