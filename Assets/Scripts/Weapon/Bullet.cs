using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Bullet : MonoBehaviour
{
    [Header("子弹属性")]
    [SerializeField]
    private float speed = 50f;
    [SerializeField]
    private float damage = 20f;
    [SerializeField]
    private float lifeTime = 3f;
    [SerializeField]
    private string ignoreTag = "Player";
    private Rigidbody rb;
    private TrailRenderer trail;
    private float damageBonus;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        trail = GetComponent<TrailRenderer>();
    }

    private void OnEnable()
    {
        damageBonus = 0f;
        if (trail != null)
        {
            trail.Clear();
        }

        rb.velocity = transform.forward * speed;
        Invoke(nameof(ReturnToPool), lifeTime);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }

    private void ReturnToPool()
    {
        ObjectPoolManager.Instance.Despawn(gameObject);
    }

    public void SetDamageBonus(float bonus)
    {
        damageBonus = bonus;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(ignoreTag)) return;
        IDamageable damageable = other.GetComponent<IDamageable>();
        if (damageable != null)
        {
            float finalDamage = damage + damageBonus;
            damageable.TakeDamage(finalDamage);
            Debug.Log($"<color=orange>命中目标: {other.name}，造成伤害: {finalDamage}，剩余血量: {damageable.CurrentHealth}</color>");
            if (Time.timeScale > 0.1f)
            {
                ObjectPoolManager.Instance.StartCoroutine(HitStopRoutine(0.05f));
            }
        }

        ReturnToPool();
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
    }
}
