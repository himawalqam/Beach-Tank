using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    [Header("UI 引用")]
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private TextMeshProUGUI ammoText;

    [Header("玩家引用")]
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerCombat playerCombat;

    private void Update()
    {
        UpdateHealthUI();
        UpdateAmmoUI();
    }

    private void UpdateHealthUI()
    {
        if (playerHealth != null && healthText != null)
        {
            // 向上取整显示血量，例如 99.5 显示为 100
            healthText.text = $"HP: {Mathf.CeilToInt(playerHealth.CurrentHealth)}";
        }
    }

    private void UpdateAmmoUI()
    {
        if (playerCombat != null && ammoText != null)
        {
            // 拼接显示弹药，例如 30 / 30
            ammoText.text = $"{playerCombat.CurrentAmmo} / {playerCombat.MaxAmmo}";
        }
    }
}