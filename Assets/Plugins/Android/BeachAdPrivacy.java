package com.beach.operations;
import com.tapsdk.tapad.TapAdSdk;
import com.tapsdk.tapad.constants.Constants;
public final class BeachAdPrivacy {
    public static void disablePersonalization() {
        TapAdSdk.putMediaGlobalSettings(Constants.Personalization.PERSONAL_ADS_TYPE,
                Constants.Personalization.PERSONAL_ADS_TYPE_LIMIT);
    }
}
