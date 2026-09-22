using UnityEngine;
using UnityEngine.Events;

public sealed class EliteEnemyFireRelay : MonoBehaviour
{
    [SerializeField] private Transform firePoint;
    [SerializeField] private UnityEvent onFire;

    public Transform FirePoint => firePoint;

    // Called by the Attack clip's Animation Event at 0.500 seconds.
    public void Fire()
    {
        onFire?.Invoke();
    }

    private void Reset()
    {
        firePoint = transform.Find("Armature/RightShoulder/RightShoulderCannon/FirePoint");
        if (firePoint == null)
            firePoint = FindChildRecursive(transform, "FirePoint");
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        foreach (Transform child in root)
        {
            if (child.name == childName) return child;
            var found = FindChildRecursive(child, childName);
            if (found != null) return found;
        }
        return null;
    }
}
