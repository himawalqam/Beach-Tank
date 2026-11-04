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
    [Header("Charge ring (screen centre crosshair)")]
    [SerializeField]
    private UnityEngine.UI.Image chargeFill;
    [SerializeField]
    private Color chargeColor = new Color(0.15f, 0.85f, 1f);
    [SerializeField]
    private Color chargeFullColor = new Color(1f, 0.85f, 0.35f);
    [SerializeField, Min(16f)]
    private float chargeRingSize = 96f;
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
        UpdateChargeVisuals();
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
        // 换弹环只负责换弹；蓄力进度改由屏幕中心的独立蓄力环显示。
        reloadFill.enabled = playerCombat.IsReloading;
        reloadFill.fillAmount = playerCombat.ReloadProgress;
    }

    /// <summary>
    /// 潮核贯穿枪的蓄力环挂在屏幕中心准星下，不再借用 PressFace（开火按钮/枪械卡槽）上的换弹环。
    /// 运行时懒创建，SampleScene 与 KingdomBattle 两个场景无需各自修改序列化引用。
    /// </summary>
    private void UpdateChargeVisuals()
    {
        bool charging = playerCombat.EquippedWeapon == 3 && playerCombat.IsChargingWeapon;
        if (!charging)
        {
            if (chargeFill != null) chargeFill.enabled = false;
            return;
        }

        EnsureChargeRing();
        if (chargeFill == null) return;
        chargeFill.enabled = true;
        chargeFill.fillAmount = playerCombat.ChargeProgress;
        chargeFill.color = playerCombat.ChargeProgress >= 0.99f ? chargeFullColor : chargeColor;
    }

    private void EnsureChargeRing()
    {
        if (chargeFill != null) return;
        RectTransform crosshair = playerCombat != null ? playerCombat.Crosshair : null;
        Transform parent = crosshair != null ? crosshair : transform.parent;
        if (parent == null) return;
        var ring = new GameObject("ChargeRadial", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        ring.transform.SetParent(parent, false);
        var rect = (RectTransform)ring.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.one * chargeRingSize;
        var image = ring.GetComponent<UnityEngine.UI.Image>();
        // 复用换弹环的镂空圆环贴图，中心不遮挡准星。
        image.sprite = reloadFill != null ? reloadFill.sprite : null;
        image.type = UnityEngine.UI.Image.Type.Filled;
        image.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        image.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
        image.fillClockwise = true;
        image.fillAmount = 0f;
        image.raycastTarget = false;
        image.color = chargeColor;
        image.enabled = false;
        chargeFill = image;
    }

    private void OnDisable()
    {
        if (reloadFill != null)
        {
            reloadFill.enabled = false;
        }

        if (chargeFill != null)
        {
            chargeFill.enabled = false;
        }
    }
}
