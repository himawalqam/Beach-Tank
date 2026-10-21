using UnityEngine;
using UnityEngine.UI;

public sealed class BeachAdPrivacyLinks : MonoBehaviour
{
    public BeachRewardedAds ads;
    public Button gamePrivacy;
    public Button adPrivacy;

    private void OnEnable()
    {
        if (gamePrivacy != null && ads != null)
        {
            gamePrivacy.gameObject.SetActive(ads.HasGamePrivacy);
        }
    }

    private void Awake()
    {
        if (gamePrivacy != null)
        {
            gamePrivacy.onClick.AddListener(() => ads.OpenGamePrivacy());
        }

        if (adPrivacy != null)
        {
            adPrivacy.onClick.AddListener(() => ads.OpenAdPrivacy());
        }
    }
}
