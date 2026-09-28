using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    public void BindPlayer(Health health, PlayerCombat weapon, PlayerWaterRefuge refuge)
    { playerHealth = health; playerCombat = weapon; playerRefuge = refuge; lastHealth = lastAmmo = lastRecoveryState = -1; }
    [Header("UI 引用")]
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private TextMeshProUGUI ammoText;
    [SerializeField] private UnityEngine.UI.Image healthFill;
    [SerializeField] private UnityEngine.UI.Image healthTrail;
    [SerializeField] private UnityEngine.UI.Image healthIcon;
    [SerializeField] private TextMeshProUGUI recoveryLabel;
    [SerializeField] private PlayerWaterRefuge playerRefuge;
    private int lastRecoveryState = -1;

    private int lastHealth = -1;
    private int lastAmmo = -1;
    private float previousFraction = 1f;
    private float trailHoldUntil;

    [Header("玩家引用")]
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerCombat playerCombat;

    private void Start()
    {
        if (playerHealth == null) return;
        previousFraction = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth));
        if (healthFill != null) healthFill.fillAmount = previousFraction;
        if (healthTrail != null) healthTrail.fillAmount = previousFraction;
    }

    private void Update()
    {
        UpdateHealthUI();
        UpdateAmmoUI();
    }

    private void UpdateHealthUI()
    {
        if (playerHealth != null)
        {
            int value = Mathf.CeilToInt(playerHealth.CurrentHealth);
            if (healthText != null && lastHealth != value)
            {
                lastHealth = value;
                healthText.text = $"{value:000} <size=55%>/ {Mathf.CeilToInt(playerHealth.MaxHealth)}</size>";
            }
            float fraction = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth));
            if (fraction < previousFraction) trailHoldUntil = Time.unscaledTime + 0.4f;
            previousFraction = fraction;
            Color tint = fraction > 0.5f ? new Color(0.2f, 0.95f, 0.8f)
                : fraction > 0.25f ? new Color(1f, 0.75f, 0.22f) : new Color(1f, 0.25f, 0.22f);
            int recoveryState = playerRefuge == null || !playerRefuge.IsHidden ? 0 : playerRefuge.IsHealing ? 2 : 1;
            if (recoveryState == 2) tint = new Color(0.3f, 1f, 0.65f);
            if (recoveryLabel != null && lastRecoveryState != recoveryState)
            {
                lastRecoveryState = recoveryState;
                recoveryLabel.text = recoveryState == 2 ? "+ 缓慢恢复" : recoveryState == 1 ? "水域 · 陆敌隐蔽" : "";
                recoveryLabel.color = recoveryState == 2 ? new Color(0.3f, 1f, 0.65f) : new Color(0.5f, 0.85f, 1f);
            }
            if (healthFill != null)
            {
                healthFill.fillAmount = fraction;
                healthFill.color = tint;
            }
            if (healthTrail != null)
            {
                if (healthTrail.fillAmount < fraction) healthTrail.fillAmount = fraction;
                else if (Time.unscaledTime >= trailHoldUntil)
                    healthTrail.fillAmount = Mathf.MoveTowards(healthTrail.fillAmount, fraction, Time.unscaledDeltaTime * 0.6f);
            }
            if (healthIcon != null)
            {
                tint.a = recoveryState == 2 ? 0.8f + Mathf.Sin(Time.unscaledTime * 3f) * 0.2f
                    : fraction <= 0.25f ? 0.65f + Mathf.Sin(Time.unscaledTime * 6f) * 0.25f : 1f;
                healthIcon.color = tint;
            }
        }
    }

    private void UpdateAmmoUI()
    {
        if (playerCombat != null && ammoText != null && lastAmmo != playerCombat.CurrentAmmo)
        {
            lastAmmo = playerCombat.CurrentAmmo;
            // 拼接显示弹药，例如 30 / 30
            ammoText.text = $"{playerCombat.CurrentAmmo} / {playerCombat.MaxAmmo}";
        }
    }
}
