using UnityEngine;

[CreateAssetMenu(menuName = "Beach/TapADN Ads")]
public sealed class BeachAdConfiguration : ScriptableObject
{
    public bool enabledForAndroid;
    public long mediaId, rewardedSpaceId;
    public string mediaKey = "", privacyPolicyUrl = "";
    public bool Valid => enabledForAndroid && mediaId > 0 && rewardedSpaceId > 0 && !string.IsNullOrWhiteSpace(mediaKey)
        && System.Uri.IsWellFormedUriString(privacyPolicyUrl, System.UriKind.Absolute) && privacyPolicyUrl.StartsWith("https://");
}
