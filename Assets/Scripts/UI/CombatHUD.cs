using TMPro;
using UnityEngine;

public class CombatHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerCombat playerCombat;

    [Header("Visuals")]
    [SerializeField] private UnityEngine.UI.Image spinnerImage;
    [SerializeField] private UnityEngine.UI.Image reloadFill;
    [SerializeField] private TextMeshProUGUI ammoLabel;
    [SerializeField] private TextMeshProUGUI modeLabel;
    private int lastAmmo = -1;
    private FireMode lastFireMode;

    private void Awake()
    {
        CacheReferences();
        UpdateStaticLabels();
        UpdateAmmoLabel(true);
    }

    private void Update()
    {
        if (playerCombat == null)
        {
            return;
        }

        UpdateAmmoLabel(false);
        UpdateReloadVisuals();

        if (playerCombat.CurrentFireMode != lastFireMode)
        {
            UpdateStaticLabels();
        }
    }

    private void CacheReferences()
    {
        if (spinnerImage == null) spinnerImage = FindChild<UnityEngine.UI.Image>("WeaponSpinner");
        if (ammoLabel == null) ammoLabel = FindChild<TextMeshProUGUI>("AmmoValue");
        if (modeLabel == null) modeLabel = FindChild<TextMeshProUGUI>("FireMode");
        if (reloadFill != null)
        {
            reloadFill.type = UnityEngine.UI.Image.Type.Filled;
            reloadFill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            reloadFill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            reloadFill.fillClockwise = true;
            reloadFill.raycastTarget = false;
            reloadFill.fillAmount = 0f;
            reloadFill.enabled = false;
        }
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private void UpdateStaticLabels()
    {
        if (playerCombat == null) return;

        lastFireMode = playerCombat.CurrentFireMode;
        if (modeLabel != null) modeLabel.text = playerCombat.CurrentFireMode.ToString().ToUpperInvariant();
    }

    private void UpdateAmmoLabel(bool force)
    {
        if (playerCombat == null || ammoLabel == null) return;
        if (!force && playerCombat.CurrentAmmo == lastAmmo) return;

        lastAmmo = playerCombat.CurrentAmmo;
        ammoLabel.text = string.Format("{0:00} / {1:00}", playerCombat.CurrentAmmo, playerCombat.MaxAmmo);
        ammoLabel.color = lastAmmo <= 5 ? new Color(1f, 0.35f, 0.25f) : Color.white;
    }

    private void UpdateReloadVisuals()
    {
        if (reloadFill == null) return;
        reloadFill.enabled = playerCombat.IsReloading;
        // Gameplay owns the clock: pause/slow motion and cancelled reloads stay in sync.
        reloadFill.fillAmount = playerCombat.ReloadProgress;
    }

    private void OnDisable()
    {
        if (reloadFill != null) reloadFill.enabled = false;
    }
}
