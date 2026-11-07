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
    [SerializeField]
    private float maxHealth = 100f;
    private float currentHealth;
    private bool isDead;
    private bool stageSafe;

    public void SetStageSafe(bool value) => stageSafe = value;

    private float protectedUntil;
    private float shield;
    private float shieldUntil;
    private float reductionUntil;
    private float reduction = 1f;

    public float Shield => Time.time < shieldUntil ? shield : 0f;

    public float ShieldRemaining => Mathf.Max(0f, shieldUntil - Time.time);

    public float ReductionRemaining => Mathf.Max(0f, reductionUntil - Time.time);

    public void GiveShield(float amount, float seconds)
    {
        shield = Mathf.Max(0f, amount);
        shieldUntil = Time.time + Mathf.Max(0f, seconds);
    }

    public void ReduceDamage(float factor, float seconds)
    {
        reduction = Mathf.Clamp(factor, 0.1f, 1f);
        reductionUntil = Time.time + Mathf.Max(0f, seconds);
    }

    public void RestoreChapterHealth(float maximum, float current)
    {
        if (float.IsNaN(maximum) || float.IsInfinity(maximum) || float.IsNaN(current) || float.IsInfinity(current)) return;
        maxHealth = Mathf.Clamp(maximum, 1f, 10000f);
        currentHealth = Mathf.Clamp(current, 0f, maxHealth);
        isDead = currentHealth <= 0f;
        protectedUntil = 0f;
        shield = shieldUntil = reductionUntil = 0f;
        OnHealthChanged?.Invoke(currentHealth / maxHealth);
    }

    private Func<bool> missionDamageAllowed;

    public void SetMissionDamageGate(Func<bool> allowed) => missionDamageAllowed = allowed;

    private Func<float> missionDamageScale;

    public void SetMissionDamageScale(Func<float> scale) => missionDamageScale = scale;

    // 实现接口：向外公开当前血量（只读）
    public float CurrentHealth => currentHealth;

    public float MaxHealth => maxHealth;

    public bool IsDead => isDead;

    public void Protect(float seconds) => protectedUntil = Mathf.Max(protectedUntil, Time.time + Mathf.Max(0f, seconds));

    public void IncreaseMaximum(float amount)
    {
        if (isDead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
        maxHealth = Mathf.Min(10000f, maxHealth + amount);
        Heal(amount + 12f);
    }

    public void SetEncounterMaxHealth(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return;
        maxHealth = Mathf.Clamp(value, 1f, 10000f);
        ResetHealth();
    }

    public void ResetHealth()
    {
        stageSafe = false;
        isDead = false;
        protectedUntil = 0f;
        shield = shieldUntil = reductionUntil = 0f;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(1f);
    }

    public float Heal(float amount)
    {
        if (isDead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
        float before = currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        if (currentHealth > before)
        {
            OnHealthChanged?.Invoke(currentHealth / maxHealth);
        }

        return currentHealth - before;
    }

    public bool Revive(float health, float protectionSeconds = 3f)
    {
        if (!isDead || health <= 0f || float.IsNaN(health) || float.IsInfinity(health)) return false;
        isDead = false;
        currentHealth = Mathf.Clamp(health, 1f, maxHealth);
        protectedUntil = Time.time + Mathf.Max(0f, protectionSeconds);
        OnHealthChanged?.Invoke(currentHealth / maxHealth);
        return true;
    }

    public event Action OnDeath;
    public event Action<float> OnHealthChanged;
    public event Action<float> OnTakeDamageEvent;
    public BeachCombatImpact ActiveImpact { get; private set; }

    public static event Action<Health, float> DamageApplied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDamageEvents()
    {
        DamageApplied = null;
    }

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float amount) => TakeDamage(amount, default);

    public float TakeDamage(float amount, BeachCombatImpact impact)
    {
        if (stageSafe || isDead || currentHealth <= 0f || Time.time < protectedUntil || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount) || missionDamageAllowed != null && !missionDamageAllowed())
        {
            return 0f;
        }

        if (missionDamageScale != null)
        {
            amount *= Mathf.Clamp(missionDamageScale(), 0.1f, 1f);
        }

        if (Time.time < reductionUntil)
        {
            amount *= reduction;
        }

        if (Shield > 0f)
        {
            float absorbed = Mathf.Min(shield, amount);
            shield -= absorbed;
            amount -= absorbed;
        }

        if (amount <= 0f) return 0f;
        float before = currentHealth;
        currentHealth -= amount;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        float lost = before - currentHealth;
        if (lost <= 0f) return 0f;
        // Keep impact context scoped to this damage, including synchronous death listeners.
        var previous = ActiveImpact;
        ActiveImpact = impact;
        try
        {
            DamageApplied?.Invoke(this, lost);
            OnTakeDamageEvent?.Invoke(amount);
            OnHealthChanged?.Invoke(currentHealth / maxHealth);
            if (currentHealth <= 0f && !isDead) Die();
        }
        finally
        {
            ActiveImpact = previous;
        }
        return lost;
    }

    private void Die()
    {
        isDead = true;
        OnDeath?.Invoke();
    }
}
