using System;
using UnityEngine;

// 【新增】：在接口里强制要求提供一个获取当前血量的属性
public interface IDamageable
{
    float CurrentHealth { get; }
    void TakeDamage(float amount);
}

public class Health : MonoBehaviour, IDamageable
{
    [Header("属性")]
    [SerializeField] private float maxHealth = 100f;

    private float currentHealth;
    private bool isDead;

    // 实现接口：向外公开当前血量（只读）
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => isDead;
    public void SetEncounterMaxHealth(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return;
        maxHealth = Mathf.Clamp(value, 1f, 10000f); ResetHealth();
    }

    public void ResetHealth()
    {
        isDead = false;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(1f);
    }

    public float Heal(float amount)
    {
        if (isDead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
        float before = currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        if (currentHealth > before) OnHealthChanged?.Invoke(currentHealth / maxHealth);
        return currentHealth - before;
    }

    public event Action OnDeath;
    public event Action<float> OnHealthChanged;
    public event Action<float> OnTakeDamageEvent;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;

        currentHealth -= amount;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

        OnTakeDamageEvent?.Invoke(amount);
        OnHealthChanged?.Invoke(currentHealth / maxHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        isDead = true;
        OnDeath?.Invoke();
    }
}
