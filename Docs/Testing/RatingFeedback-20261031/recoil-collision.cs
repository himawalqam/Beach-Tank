// execute_code method body. Temporary additive physics scene, no saves or Play Mode.
// Catches the old minDistance clamp pushing a camera beyond a nearby wall, and recoil clipping it.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool dirty = original.isDirty;
var cursorLock = Cursor.lockState;
bool cursorVisible = Cursor.visible;
var random = UnityEngine.Random.state;
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
var result = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, label) => { result.Add((ok ? "PASS " : "FAIL ") + label); if (!ok) failed++; };
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
try
{
    var origin = new Vector3(10000f, 10000f, 10000f);
    var target = new GameObject("Recoil collision target");
    target.transform.position = origin;
    var cameraObject = new GameObject("Recoil collision camera");
    var follow = cameraObject.AddComponent<CameraFollow>();
    follow.BindPlayer(target.transform, null);
    foreach (string field in new[] { "sideOffset", "targetHeight", "cameraHeight" }) follow.GetType().GetField(field, flags).SetValue(follow, 0f);
    follow.GetType().GetField("collisionLayers", flags).SetValue(follow, (LayerMask)(1 << 29));
    follow.ResetForRun();
    follow.GetType().GetField("pitch", flags).SetValue(follow, 0f);
    follow.GetType().GetField("currentCameraPosition", flags).SetValue(follow, origin + Vector3.back * 6f);
    cameraObject.transform.SetPositionAndRotation(origin + Vector3.back * 6f, Quaternion.identity);
    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
    wall.name = "Near-wall recoil collision fixture";
    wall.layer = 29;
    wall.transform.position = origin + Vector3.back;
    wall.transform.localScale = new Vector3(10f, 10f, 0.25f);
    Physics.SyncTransforms();
    var collide = follow.GetType().GetMethod("CheckCameraCollision", flags);
    Vector3 safe = (Vector3)collide.Invoke(follow, new object[] { origin, origin + Vector3.back * 6f });
    check(safe.z > origin.z - 0.7f && safe.z < origin.z, "near wall can shorten camera distance below the normal two-metre zoom minimum");
    for (int i = 0; i < 100; i++) follow.ApplyRecoil(1f, 0f, 0.05f);
    follow.GetType().GetMethod("FollowTarget", flags).Invoke(follow, null);
    check(cameraObject.transform.position.z > origin.z - 0.7f, "bounded backward recoil is collision-checked at final rendered position");
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    Cursor.lockState = cursorLock;
    Cursor.visible = cursorVisible;
    UnityEngine.Random.state = random;
}
check(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == original && original.isDirty == dirty && !EditorApplication.isPlaying, "original scene and Edit Mode preserved");
return failed + " failed / " + result.Count + " collision checks\n" + string.Join("\n", result);
