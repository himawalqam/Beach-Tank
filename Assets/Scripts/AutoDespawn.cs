using UnityEngine;

public class AutoDespawn : MonoBehaviour
{
    [Tooltip("特效存活时间，通常粒子播放完就回收，比如 1 秒或 2 秒")]
    [SerializeField]
    private float lifeTime = 1f;

    private void OnEnable()
    {
        // 物体激活时，开始倒计时回收
        Invoke(nameof(DespawnObj), lifeTime);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }

    private void DespawnObj()
    {
        // 调用我们刚刚写好的对象池回收它
        ObjectPoolManager.Instance.Despawn(gameObject);
    }
}
