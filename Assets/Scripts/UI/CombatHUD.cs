using TMPro;
using UnityEngine;

public class CombatHUD : MonoBehaviour
{
    public void BindPlayer(PlayerCombat weapon)
    {
        playerCombat = weapon;
        lastAmmo = lastMaxAmmo = lastReserve = -1;
    }

    [Header("References")]
    [SerializeField]
    private PlayerCombat playerCombat;
    [Header("Visuals")]
    [SerializeField]
    private UnityEngine.UI.Image spinnerImage;
    [SerializeField]
    private UnityEngine.UI.Image reloadFill;
    [SerializeField]
    private TextMeshProUGUI ammoLabel;
    [SerializeField]
    private TextMeshProUGUI reserveLabel;
    [SerializeField]
    private TextMeshProUGUI modeLabel;
    [SerializeField]
    private TextMeshProUGUI weaponLabel;
    private int lastAmmo = -1;
    private int lastMaxAmmo = -1;
    private int lastReserve = -1;
    private bool lastUnlimitedAmmo;
    private FireMode lastFireMode;
    private int lastChargePercent = -1;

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
        if (weaponLabel != null && weaponLabel.text != playerCombat.WeaponTitle)
        {
            weaponLabel.text = playerCombat.WeaponTitle;
        }

        if (playerCombat.CurrentFireMode != lastFireMode)
        {
            UpdateStaticLabels();
        }
        int charge = playerCombat.EquippedWeapon == 3 ? Mathf.RoundToInt(playerCombat.ChargeProgress * 100f) : -1;
        if (charge != lastChargePercent)
        {
            lastChargePercent = charge;
            if (modeLabel != null)
            {
                if (charge >= 0) modeLabel.text = playerCombat.IsChargingWeapon ? "蓄能 " + charge + "%" : "按住蓄能";
                else UpdateStaticLabels();
            }
        }
    }

    private void CacheReferences()
    {
        if (spinnerImage == null)
        {
            spinnerImage = FindChild<UnityEngine.UI.Image>("WeaponSpinner");
        }

        if (ammoLabel == null)
        {
            ammoLabel = FindChild<TextMeshProUGUI>("AmmoValue");
        }

        if (reserveLabel == null)
        {
            reserveLabel = FindChild<TextMeshProUGUI>("ReserveValue");
        }

        if (modeLabel == null)
        {
            modeLabel = FindChild<TextMeshProUGUI>("FireMode");
        }

        if (weaponLabel == null)
        {
            weaponLabel = FindChild<TextMeshProUGUI>("WeaponTitle");
        }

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
        if (modeLabel != null)
        {
            modeLabel.text = playerCombat.CurrentFireMode == FireMode.Auto ? "全自动" : playerCombat.CurrentFireMode == FireMode.Burst ? "三连发" : "单发";
        }
    }

    private void UpdateAmmoLabel(bool force)
    {
        if (playerCombat == null || ammoLabel == null) return;
        bool unlimited = playerCombat.HasUnlimitedAmmo;
        if (!force && playerCombat.CurrentAmmo == lastAmmo && playerCombat.MaxAmmo == lastMaxAmmo && playerCombat.ReserveAmmo == lastReserve && unlimited == lastUnlimitedAmmo)
        {
            return;
        }

        lastAmmo = playerCombat.CurrentAmmo;
        lastMaxAmmo = playerCombat.MaxAmmo;
        lastReserve = playerCombat.ReserveAmmo;
        lastUnlimitedAmmo = unlimited;
        ammoLabel.text = unlimited ? "不耗弹" : reserveLabel != null ? string.Format("{0:00} / {1:00}", lastAmmo, lastMaxAmmo) : string.Format("{0:00}<size=60%> / {1:00}  ·  备弹 {2:00}</size>", lastAmmo, lastMaxAmmo, lastReserve);
        if (reserveLabel != null)
        {
            reserveLabel.text = "备弹 " + lastReserve.ToString("00");
        }

        ammoLabel.color = !unlimited && lastAmmo <= 5 ? new Color(1f, 0.65f, 0.45f) : new Color32(255, 247, 223, 255);
    }

    private void UpdateReloadVisuals()
    {
        if (reloadFill == null) return;
        reloadFill.enabled = playerCombat.IsReloading || playerCombat.IsChargingWeapon;
        // Gameplay owns the clock: pause/slow motion and cancelled reloads stay in sync.
        reloadFill.fillAmount = playerCombat.IsChargingWeapon ? playerCombat.ChargeProgress : playerCombat.ReloadProgress;
    }

    private void OnDisable()
    {
        if (reloadFill != null)
        {
            reloadFill.enabled = false;
        }
    }
}
