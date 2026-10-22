if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var folder = "Docs/Art/BackgroundCandidates-20261022/";
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var type = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
var files = new[] { "01-CoastalMorning", "02-KingdomGate", "03-MistyHarbor", "04-KingdomSunset", "05-TwilightCourtyard" };
return BeachValidationStorageScope.Run(() =>
{
    using (var fixture = (IDisposable)Activator.CreateInstance(type, new object[] { true }))
    {
        var root = (GameObject)field(fixture, "Root");
        var menu = root.GetComponent<BeachMainMenu>();
        typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
        type.GetMethod("Resize").Invoke(fixture, new object[] { 1920, 1080, new Rect(0, 0, 1920, 1080) });
        var background = root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(image => image.name == "BeachBackground");
        var camera = (Camera)field(fixture, "Camera");
        var target = (RenderTexture)type.GetProperty("Texture").GetValue(fixture);
        var previous = RenderTexture.active;
        foreach (string file in files)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            texture.LoadImage(System.IO.File.ReadAllBytes(folder + file + ".png"));
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            var bitmap = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                background.sprite = sprite;
                background.preserveAspect = false;
                type.GetMethod("Layout").Invoke(fixture, null);
                camera.Render();
                RenderTexture.active = target;
                bitmap.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                bitmap.Apply();
                System.IO.File.WriteAllBytes(folder + "Menu-" + file + ".png", bitmap.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                background.sprite = null;
                UnityEngine.Object.DestroyImmediate(sprite);
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(bitmap);
            }
        }
    }
    return "Five real-menu previews rendered in an isolated Edit Mode fixture; original background unchanged";
});
