using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class BeachEnemyBars : MonoBehaviour
{
    [SerializeField]
    private RectTransform template;

    private sealed class Bar
    {
        public RectTransform rect;
        public Image fill;
    }

    private readonly List<Bar> bars = new List<Bar>();
    private Camera worldCamera;
    private Canvas canvas;
    private float next;

    private void Awake()
    {
        canvas = GetComponentInParent<Canvas>();
        if (template != null)
        {
            template.gameObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (template == null || Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.06f;
        if (worldCamera == null)
        {
            worldCamera = Camera.main;
        }

        if (worldCamera == null) return;
        int used = 0;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy == null || enemy.State == EnemyAI.AIState.Dead || enemy.GetComponent<BeachBossController>() != null) continue;
            var hp = enemy.GetComponent<Health>();
            if (hp == null || hp.IsDead) continue;
            Vector3 screen = worldCamera.WorldToScreenPoint(enemy.transform.position + Vector3.up * 1.6f);
            if (screen.z <= 0 || screen.z > 45 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height || used >= 24)
            {
                continue;
            }

            if (bars.Count <= used)
            {
                var rect = Instantiate(template, transform);
                var title = rect.Find("Title");
                if (title != null)
                {
                    title.gameObject.SetActive(false);
                }

                bars.Add(new Bar { rect = rect, fill = rect.Find("Track/Fill").GetComponent<Image>() });
            }

            var bar = bars[used++];
            bar.rect.gameObject.SetActive(true);
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform,
                screen,
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                out local
            );
            bar.rect.anchoredPosition = local;
            bar.fill.fillAmount = hp.CurrentHealth / hp.MaxHealth;
            bar.fill.color = bar.fill.fillAmount < 0.3f ? new Color(1, 0.3f, 0.3f) : new Color(1f, 0.75f, 0.25f);
        }

        for (int i = used; i < bars.Count; i++)
        {
            bars[i].rect.gameObject.SetActive(false);
        }
    }
}
