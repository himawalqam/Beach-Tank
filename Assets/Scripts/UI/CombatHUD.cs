using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CombatHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerCombat playerCombat;

    [Header("Visuals")]
    [SerializeField] private Image spinnerImage;
    [SerializeField] private Image reloadFill;
    [SerializeField] private TextMeshProUGUI ammoLabel;
    [SerializeField] private TextMeshProUGUI modeLabel;
    [SerializeField] private TextMeshProUGUI reloadLabel;
    [SerializeField] private Sprite[] spinnerFrames;
    [SerializeField] private float spinnerFrameRate = 18f;
    [SerializeField] private float reloadDuration = 2f;

    private float reloadStartedAt = -1f;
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
        if (spinnerImage == null) spinnerImage = FindChild<Image>("WeaponSpinner");
        if (reloadFill == null) reloadFill = FindChild<Image>("ReloadFill");
        if (ammoLabel == null) ammoLabel = FindChild<TextMeshProUGUI>("AmmoValue");
        if (modeLabel == null) modeLabel = FindChild<TextMeshProUGUI>("FireMode");
        if (reloadLabel == null) reloadLabel = FindChild<TextMeshProUGUI>("ReloadLabel");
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
    }

    private void UpdateReloadVisuals()
    {
        bool isReloading = playerCombat.IsReloading;
        if (isReloading)
        {
            if (reloadStartedAt < 0f) reloadStartedAt = Time.unscaledTime;

            float progress = Mathf.Clamp01((Time.unscaledTime - reloadStartedAt) / Mathf.Max(0.01f, reloadDuration));
            if (reloadFill != null)
            {
                reloadFill.enabled = true;
                reloadFill.fillAmount = progress;
            }

            if (reloadLabel != null) reloadLabel.enabled = true;
            if (spinnerImage != null && spinnerFrames != null && spinnerFrames.Length > 0)
            {
                int frame = Mathf.FloorToInt(Time.unscaledTime * spinnerFrameRate) % spinnerFrames.Length;
                spinnerImage.sprite = spinnerFrames[frame];
                spinnerImage.transform.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 180f);
                spinnerImage.color = Color.Lerp(Color.white, new Color(0.2f, 0.9f, 1f), progress);
            }
        }
        else
        {
            reloadStartedAt = -1f;
            if (reloadFill != null)
            {
                reloadFill.enabled = false;
                reloadFill.fillAmount = 0f;
            }

            if (reloadLabel != null) reloadLabel.enabled = false;
            if (spinnerImage != null)
            {
                spinnerImage.transform.localEulerAngles = Vector3.zero;
                spinnerImage.color = Color.white;
                if (spinnerFrames != null && spinnerFrames.Length > 0)
                    spinnerImage.sprite = spinnerFrames[spinnerFrames.Length - 1];
            }
        }
    }
}
