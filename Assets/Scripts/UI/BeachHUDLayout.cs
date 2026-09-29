using UnityEngine;

/// <summary>Screen adaptation changes widths/heights only; Canvas and child scales remain one.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class BeachHUDLayout : MonoBehaviour
{
    private RectTransform safe, hud;
    private Vector2 lastSize;
    private static readonly string[] Panels = { "StartPanel", "UpgradePanel", "PausePanel", "ResultPanel", "SupplyPanel", "AdPlaceholderPanel", "RevivePanel" };
    private void OnEnable() { safe = transform.Find("SafeArea") as RectTransform; hud = safe != null ? safe.Find("GameplayHUD") as RectTransform : null; lastSize = Vector2.zero; }
    private void LateUpdate()
    {
        if (safe == null || hud == null || safe.rect.size == lastSize || safe.rect.width <= 0f) return;
        lastSize = safe.rect.size;
        float width = Mathf.Min(600f, lastSize.x * 0.38f);
        Width(hud.Find("WaveBackdrop"), width); Width(hud.Find("Wave"), width - 24f); Width(hud.Find("Encounter"), width - 24f);
        var health = (RectTransform)hud.Find("HealthPanel");
        Width(health, Mathf.Min(250f, lastSize.x * 0.16f)); health.anchoredPosition = new Vector2(20f + health.sizeDelta.x * 0.5f, -59f);
        float walletWidth = Mathf.Min(192f, lastSize.x * 0.15f);
        var wallet = (RectTransform)safe.Find("WalletBackdrop"); var label = (RectTransform)safe.Find("Wallet");
        Width(wallet, walletWidth); Width(label, walletWidth - 16f);
        wallet.anchoredPosition = label.anchoredPosition = new Vector2(-20f - walletWidth * 0.5f, -40f);
        float magazineWidth = Mathf.Min(300f, lastSize.x * 0.38f);
        Width(hud.Find("CombatHUD"), magazineWidth);
        var icon = hud.Find("WaterRecoveryIcon") as RectTransform;
        if (icon != null) icon.anchoredPosition = new Vector2(magazineWidth * 0.5f + 28f, 66f);
        var view = GetComponent<BeachRunUI>();
        foreach (string panel in Panels)
        {
            var card = safe.Find(panel + "/Card") as RectTransform;
            if (card == null) continue;
            bool ammoOnly = panel == "SupplyPanel" && view != null && view.AmmoOnlySupply;
            card.sizeDelta = new Vector2(Mathf.Min(panel == "RevivePanel" || ammoOnly ? 580f : 860f, lastSize.x * 0.84f),
                Mathf.Min(panel == "RevivePanel" ? 380f : ammoOnly ? 420f : 560f, lastSize.y * 0.80f));
        }
    }
    private static void Width(Transform item, float width)
    {
        if (item == null) return;
        var rect = (RectTransform)item; rect.sizeDelta = new Vector2(Mathf.Max(1f, width), rect.sizeDelta.y);
    }
}
