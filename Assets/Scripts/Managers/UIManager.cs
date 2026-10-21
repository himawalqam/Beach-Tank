using UnityEngine;
using TMPro;
using DG.Tweening;

public class UIManager : MonoBehaviour
{
    public void BindPlayer(Health health, PlayerCombat weapon, PlayerWaterRefuge refuge)
    {
        playerHealth = health;
        playerCombat = weapon;
        playerRefuge = refuge;
        lastHealth = lastAmmo = lastRecoveryState = -1;
    }

    [Header("UI 引用")]
    [SerializeField]
    private TextMeshProUGUI healthText;
    [SerializeField]
    private TextMeshProUGUI ammoText;
    [SerializeField]
    private UnityEngine.UI.Image healthFill;
    [SerializeField]
    private UnityEngine.UI.Image healthTrail;
    [SerializeField]
    private UnityEngine.UI.Image healthIcon;
    [SerializeField]
    private TextMeshProUGUI recoveryLabel;
    [SerializeField]
    private PlayerWaterRefuge playerRefuge;
    private int lastRecoveryState = -1;
    private int lastHealth = -1;
    private int lastAmmo = -1;
    private float previousFraction = 1f;
    private Tween healthMotion;
    private Tween trailMotion;
    private Tween iconPulse;
    private int pulseState = -1;
    [Header("玩家引用")]
    [SerializeField]
    private Health playerHealth;
    [SerializeField]
    private PlayerCombat playerCombat;

    private void Start()
    {
        if (playerHealth == null) return;
        previousFraction = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth));
        if (healthFill != null)
        {
            healthFill.fillAmount = previousFraction;
        }

        if (healthTrail != null)
        {
            healthTrail.fillAmount = previousFraction;
        }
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
                healthText.text = $"{value} <size=65%>/ {Mathf.CeilToInt(playerHealth.MaxHealth)}</size>";
            }

            float fraction = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth));
            bool changed = Mathf.Abs(fraction - previousFraction) > 0.0001f;
            previousFraction = fraction;
            Color tint = fraction > 0.5f ? new Color(0.2f, 0.95f, 0.8f) : fraction > 0.25f ? new Color(1f, 0.75f, 0.22f) : new Color(1f, 0.25f, 0.22f);
            int recoveryState = playerRefuge == null || !playerRefuge.IsHidden ? 0 : playerRefuge.IsHealing ? 2 : 1;
            if (recoveryState == 2)
            {
                tint = new Color(0.3f, 1f, 0.65f);
            }

            if (recoveryLabel != null && lastRecoveryState != recoveryState)
            {
                lastRecoveryState = recoveryState;
                recoveryLabel.text = recoveryState == 2 ? "+ 缓慢恢复" : recoveryState == 1 ? "水域 · 陆敌隐蔽" : "";
                recoveryLabel.color = recoveryState == 2 ? new Color(0.3f, 1f, 0.65f) : new Color(0.5f, 0.85f, 1f);
            }

            if (healthFill != null)
            {
                if (changed)
                {
                    healthMotion?.Kill();
                    healthMotion = healthFill.DOFillAmount(fraction, 0.13f).SetUpdate(true).SetEase(Ease.OutQuad);
                }

                healthFill.color = tint;
            }

            if (healthTrail != null)
            {
                if (changed)
                {
                    trailMotion?.Kill();
                    trailMotion = healthTrail.DOFillAmount(fraction, 0.40f).SetDelay(fraction < healthTrail.fillAmount ? 0.35f : 0f).SetUpdate(true).SetEase(Ease.OutQuad);
                }
            }

            if (healthIcon != null)
            {
                int wanted = recoveryState == 2 ? 2 : fraction <= 0.25f ? 1 : 0;
                if (wanted != pulseState)
                {
                    pulseState = wanted;
                    iconPulse?.Kill();
                    healthIcon.color = tint;
                    if (wanted != 0)
                    {
                        iconPulse = healthIcon.DOFade(wanted == 1 ? 0.4f : 0.65f, wanted == 1 ? 0.45f : 0.8f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetEase(Ease.InOutSine);
                    }
                }
                else if (wanted == 0)
                {
                    healthIcon.color = tint;
                }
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

    private void OnDisable()
    {
        healthMotion?.Kill();
        trailMotion?.Kill();
        iconPulse?.Kill();
        pulseState = -1;
    }
}
