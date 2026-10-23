if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("EditMode only");
var failures = new List<string>();
int checks = 0;
Action<bool, string> check = (valid, message) =>
{
    checks++;
    if (!valid) failures.Add(message);
};
check(PlayerSettings.defaultInterfaceOrientation == UIOrientation.AutoRotation, "Automatic orientation enabled");
check(PlayerSettings.Android.autoRotationBehavior == AndroidAutoRotationBehavior.Sensor, "Sensor rotation ignores system auto-rotate lock");
check(PlayerSettings.allowedAutorotateToLandscapeLeft, "Left landscape allowed");
check(PlayerSettings.allowedAutorotateToLandscapeRight, "Right landscape allowed");
check(!PlayerSettings.allowedAutorotateToPortrait, "Portrait prohibited");
check(!PlayerSettings.allowedAutorotateToPortraitUpsideDown, "Upside-down portrait prohibited");
return new
{
    checks,
    passed = checks - failures.Count,
    failures,
    orientation = PlayerSettings.defaultInterfaceOrientation.ToString(),
    behavior = PlayerSettings.Android.autoRotationBehavior.ToString(),
    target = EditorUserBuildSettings.activeBuildTarget.ToString()
};
