using UnityEngine;

/// <summary>
/// Visual variants share the existing wrist socket, muzzle and foregrip; no duplicated combat logic.
/// </summary>
public sealed class BeachWeaponVisuals : MonoBehaviour
{
    [SerializeField]
    private Transform weaponRoot;
    [SerializeField]
    private Transform firePoint;
    [SerializeField]
    private Transform leftHandGrip;
    [SerializeField]
    private Renderer originalRenderer;
    [SerializeField]
    private GameObject[] models;
    [SerializeField]
    private GameObject authoredPreview;
    [SerializeField]
    private bool normalizeModelScale;
    [SerializeField]
    private Vector3 leftGripContactOffset;
    private GameObject[] instances;
    private Vector3 originalMuzzle;
    private Vector3 originalGrip;
    private Quaternion originalGripRotation;
    private int selected = -1;

    public int Selected => selected;

    public void Select(int index)
    {
        if (index == BeachWeaponCatalog.IronGuard) return;
        if (weaponRoot == null || models == null || index < 0 || index >= models.Length || selected == index) return;
        if (instances == null)
        {
            if (authoredPreview != null)
            {
                authoredPreview.SetActive(false);
            }

            instances = new GameObject[models.Length];
            originalMuzzle = firePoint.localPosition;
            originalGrip = leftHandGrip.localPosition;
            originalGripRotation = leftHandGrip.localRotation;
        }

        if (models[index] != null && instances[index] == null)
        {
            instances[index] = Instantiate(models[index], weaponRoot, false);
            if (normalizeModelScale)
            {
                FitModel(instances[index].transform, weaponRoot);
            }

            foreach (var t in instances[index].GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = weaponRoot.gameObject.layer;
            }
        }

        for (int i = 0; i < instances.Length; i++)
        {
            if (instances[i] != null)
            {
                instances[i].SetActive(i == index);
            }
        }

        if (originalRenderer != null)
        {
            originalRenderer.enabled = models[index] == null;
        }
        // 保留已校准的左右手骨骼轴，只换每把枪的枪口与前握把位置。
        var model = instances[index];
        var muzzle = model != null ? model.transform.Find("Muzzle") : null;
        var grip = model != null ? model.transform.Find("LeftHandGrip") : null;
        firePoint.localPosition = muzzle != null ? weaponRoot.InverseTransformPoint(muzzle.position) : originalMuzzle;
        // New native models author their contact directly; retain legacy corrections for the preserved weapons.
        Vector3 contactOffset = index >= 1 && index <= 3 ? Vector3.zero : leftGripContactOffset;
        leftHandGrip.localPosition = grip != null ? weaponRoot.InverseTransformPoint(grip.position) + contactOffset : originalGrip;
        leftHandGrip.localRotation = grip != null ? grip.localRotation * originalGripRotation : originalGripRotation;
        selected = index;
    }

    public static void FitModel(Transform model, Transform socket)
    {
        Vector3 scale = socket.lossyScale;
        var compensation = new Vector3(
            1f / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            1f / Mathf.Max(0.001f, Mathf.Abs(scale.y)),
            1f / Mathf.Max(0.001f, Mathf.Abs(scale.z))
        );
        var hand = model.Find("RightHandContact");
        Vector3 anchor = hand != null ? hand.localPosition : Vector3.zero;
        model.localScale = compensation;
        model.localPosition = anchor - Vector3.Scale(anchor, compensation);
    }
}
