using UnityEngine;

/// <summary>Visual variants share the existing wrist socket, muzzle and foregrip; no duplicated combat logic.</summary>
public sealed class BeachWeaponVisuals : MonoBehaviour
{
    [SerializeField] private Transform weaponRoot, firePoint, leftHandGrip;
    [SerializeField] private Renderer originalRenderer;
    [SerializeField] private GameObject[] models;
    private GameObject[] instances;
    private Vector3 originalMuzzle, originalGrip;
    private int selected = -1;
    public int Selected => selected;
    public void Select(int index)
    {
        if (weaponRoot == null || models == null || index < 0 || index >= models.Length || selected == index) return;
        if (instances == null)
        {
            instances = new GameObject[models.Length];
            originalMuzzle = firePoint.localPosition; originalGrip = leftHandGrip.localPosition;
        }
        if (models[index] != null && instances[index] == null)
        {
            instances[index] = Instantiate(models[index], weaponRoot, false);
            foreach (var t in instances[index].GetComponentsInChildren<Transform>(true)) t.gameObject.layer = weaponRoot.gameObject.layer;
        }
        for (int i = 0; i < instances.Length; i++) if (instances[i] != null) instances[i].SetActive(i == index);
        if (originalRenderer != null) originalRenderer.enabled = models[index] == null;
        // 保留已校准的左右手骨骼轴，只换每把枪的枪口与前握把位置。
        var model = instances[index];
        var muzzle = model != null ? model.transform.Find("Muzzle") : null;
        var grip = model != null ? model.transform.Find("LeftHandGrip") : null;
        firePoint.localPosition = muzzle != null ? weaponRoot.InverseTransformPoint(muzzle.position) : originalMuzzle;
        leftHandGrip.localPosition = grip != null ? weaponRoot.InverseTransformPoint(grip.position) : originalGrip;
        selected = index;
    }
}
