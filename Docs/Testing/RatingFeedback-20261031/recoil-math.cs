// execute_code method body. Pure math only: no objects, scenes, assets, or saves.
// Catches: missing/uncapped kick, frame-dependent return, failure to clear, or lost weapon distinction.
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, label) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + label);
    if (!ok) failed++;
};
var assembly = typeof(CameraFollow).Assembly;
var springType = assembly.GetType("BeachRecoilSpring");
if (springType == null)
{
    check(false, "camera and weapon have a bounded return spring (feature absent)");
    return string.Join("\n", report);
}
var kick = springType.GetMethod("Kick");
var step = springType.GetMethod("Step");
var reset = springType.GetMethod("Reset");
var offset = springType.GetProperty("Offset");
var cap = new Vector3(5f, 2f, 0.15f);
var impulse = new Vector3(1f, 0.3f, 0.04f);
System.Func<object> spring = () => System.Activator.CreateInstance(springType);
System.Func<object, Vector3> value = itemState => (Vector3)offset.GetValue(itemState, null);
object state = spring();
kick.Invoke(state, new object[] { impulse, cap });
check((value(state) - impulse).sqrMagnitude < 0.0000001f, "accepted shot immediately moves both angular and backward offsets");
step.Invoke(state, new object[] { 0f, 15f });
check(value(state) == impulse, "paused delta preserves recoil without advancing it");
step.Invoke(state, new object[] { -1f, 15f });
check(value(state) == impulse, "negative delta cannot amplify recoil");
for (int i = 0; i < 1000; i++) kick.Invoke(state, new object[] { impulse, cap });
check(value(state) == cap, "unlimited same-frame shots cannot exceed pitch/yaw/kick bounds");
for (int i = 0; i < 120; i++) step.Invoke(state, new object[] { 1f / 60f, 15f });
check(value(state).sqrMagnitude < 0.0000001f, "release returns all channels to neutral within two seconds");
object slow = spring();
object fast = spring();
kick.Invoke(slow, new object[] { impulse, cap });
kick.Invoke(fast, new object[] { impulse, cap });
for (int i = 0; i < 8; i++) step.Invoke(slow, new object[] { 1f / 30f, 15f });
for (int i = 0; i < 32; i++) step.Invoke(fast, new object[] { 1f / 120f, 15f });
check((value(slow) - value(fast)).magnitude < 0.00001f, "30 and 120 fps produce the same return at equal elapsed time");
state = spring();
kick.Invoke(state, new object[] { impulse, cap });
float previous = value(state).x;
bool bounded = true;
for (int i = 0; i < 90; i++)
{
    step.Invoke(state, new object[] { 1f / 60f, 15f });
    float current = value(state).x;
    bounded &= current >= -0.00001f && current <= previous + 0.00001f;
    previous = current;
}
check(bounded, "single-shot return does not overshoot or oscillate below neutral");
kick.Invoke(state, new object[] { impulse, cap });
reset.Invoke(state, null);
check(value(state) == Vector3.zero, "run cancellation clears every recoil channel immediately");
var profiles = assembly.GetType("BeachRecoil");
var profile = profiles.GetMethod("ForWeapon");
var pitches = new System.Collections.Generic.HashSet<float>();
for (int i = 0; i < 6; i++)
{
    object item = profile.Invoke(null, new object[] { i });
    var camera = (Vector3)item.GetType().GetField("Camera").GetValue(item);
    var weapon = (Vector3)item.GetType().GetField("Weapon").GetValue(item);
    check(camera.x > 0f && camera.z > 0f && weapon.x > camera.x && weapon.z > 0f, "weapon " + i + " has camera lift/kick and stronger held-gun lift");
    pitches.Add(weapon.x);
}
check(pitches.Count == 6, "all six weapons have distinct held-gun recoil");
return failed + " failed / " + report.Count + " recoil checks\n" + string.Join("\n", report);
