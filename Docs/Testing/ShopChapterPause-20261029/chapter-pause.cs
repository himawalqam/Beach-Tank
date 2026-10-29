if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
System.Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
System.Action<object, string> call = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, name) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + name);
    if (!ok) failed++;
};
System.Func<object, RectTransform, Rect> pixels = (fixture, rect) =>
    (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { rect });
System.Action<object, string> capture = (fixture, name) =>
{
    var camera = (Camera)field(fixture, "Camera");
    var texture = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
    var active = RenderTexture.active;
    var bitmap = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
    try
    {
        camera.Render();
        RenderTexture.active = texture;
        bitmap.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        bitmap.Apply();
        System.IO.File.WriteAllBytes("Docs/Testing/ShopChapterPause-20261029/" + name + ".png", bitmap.EncodeToPNG());
    }
    finally
    {
        RenderTexture.active = active;
        UnityEngine.Object.DestroyImmediate(bitmap);
    }
};
var sizes = new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) };
bool developer = EditorUserBuildSettings.development;
try
{
    EditorUserBuildSettings.development = false;
    using (var fixture = (System.IDisposable)System.Activator.CreateInstance(fixtureType, new object[] { true }))
    {
        var root = (GameObject)field(fixture, "Root");
        var menu = root.GetComponentInChildren<BeachChapterMenu>(true);
        var strip = (BeachChapterScroll)field(menu, "scroll");
        var cards = (UnityEngine.UI.Button[])field(menu, "cards");
        int selected = 0;
        foreach (var size in sizes)
        {
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
            menu.Open(25, 4, id => selected = id);
            call(fixture, "Layout");
            menu.Layout();
            Canvas.ForceUpdateCanvases();
            check(menu.Page == 0 && menu.SelectedId == 4, size + " chapter4 opens its complete first page");
            for (int page = 0; page < 5; page++)
            {
                if (page > 0) menu.Next();
                Canvas.ForceUpdateCanvases();
                Rect viewport = pixels(fixture, strip.viewport);
                int complete = 0;
                int partial = 0;
                bool expected = true;
                for (int i = 0; i < cards.Length; i++)
                {
                    Rect card = pixels(fixture, (RectTransform)cards[i].transform);
                    bool full = card.xMin >= viewport.xMin - 0.5f && card.xMax <= viewport.xMax + 0.5f;
                    bool visible = card.xMax > viewport.xMin + 0.5f && card.xMin < viewport.xMax - 0.5f;
                    if (full) complete++;
                    if (visible && !full) partial++;
                    expected &= full == (i >= page * 5 && i < page * 5 + 5);
                }
                string tag = size + " page=" + page;
                check(complete == 5 && partial == 0 && expected, tag + " exactly five intended complete cards and no adjacent peeking");
                var pageLabel = (TMPro.TextMeshProUGUI)field(menu, "pageLabel");
                check(menu.Page == page && pageLabel.text.StartsWith((page + 1).ToString("00") + " / 05"), tag + " five-page counter matches layout");
                check(((UnityEngine.UI.Button)field(menu, "previousButton")).interactable == (page > 0)
                    && ((UnityEngine.UI.Button)field(menu, "nextButton")).interactable == (page < 4), tag + " navigation bounds are correct");
                bool actMatches = true;
                for (int act = 0; act < 5; act++)
                {
                    var definition = BeachCampaignCatalog.ActForChapter(new[] { 1, 6, 13, 19, 23 }[act]);
                    bool active = strip.transform.parent.Find("CampaignAct" + act).GetComponent<UnityEngine.UI.Image>().color.r < 0.2f;
                    actMatches &= active == (definition.First <= page * 5 + 5 && definition.Last >= page * 5 + 1);
                }
                check(actMatches, tag + " true story acts intersecting the visible page are highlighted");
                if ((size.x == 1600 && (page == 0 || page == 2 || page == 4)) || (size.x != 1600 && page == 2))
                    capture(fixture, "Chapters-" + size.x + "x" + size.y + "-Page" + (page + 1));
            }
            foreach (var card in cards)
            {
                bool fits = true;
                foreach (var text in card.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                {
                    text.ForceMeshUpdate();
                    fits &= !text.isTextOverflowing;
                }
                check(fits, size + " card copy fits " + card.name);
            }
            menu.Previous();
            var pointer = (UnityEngine.EventSystems.PointerEventData)fixtureType.GetMethod("Pointer").Invoke(fixture,
                new object[] { 70, pixels(fixture, strip.viewport).center });
            pointer.pressPosition = pointer.position;
            strip.OnInitializePotentialDrag(pointer);
            strip.OnBeginDrag(pointer);
            pointer.position += new Vector2(-pixels(fixture, strip.viewport).width * 0.35f, 0f);
            pointer.delta = new Vector2(-100f, 0f);
            strip.OnDrag(pointer);
            strip.OnEndDrag(pointer);
            check(menu.Page == 4, size + " actual native drag snaps to the next five-chapter page");
            cards[20].onClick.Invoke();
            check(selected == 0 && menu.IsOpen, size + " same-frame drag release cannot select a card");
            menu.Open(25, 6, id => selected = id);
            check(menu.Page == 1, size + " current chapter6 opens page2");
            menu.Open(1, 1, id => selected = id);
            cards[1].onClick.Invoke();
            check(selected == 0 && menu.IsOpen && ((TMPro.TextMeshProUGUI)field(menu, "detailLabel")).text.Contains("尚未开启"),
                size + " locked chapter click is rejected with an accurate explanation");
            menu.Open(25, 13, id => selected = id);
            cards[12].onClick.Invoke();
            check(selected == 13 && !menu.IsOpen, size + " unlocked card retains its real selection callback");
            selected = 0;
        }
        menu.Open(25, 13, id => { });
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 1920, 1080, new Rect(32, 20, 1856, 1040) });
        call(menu, "LateUpdate");
        Canvas.ForceUpdateCanvases();
        check(menu.Page == 2 && Mathf.Abs(strip.content.anchoredPosition.x + ((float)field(menu, "step")) * 10f) < 0.1f,
            "resizing preserves the current five-chapter page and exact alignment");
    }
}
finally
{
    EditorUserBuildSettings.development = developer;
}
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var fixture = (System.IDisposable)System.Activator.CreateInstance(fixtureType, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        var safe = root.transform.Find("SafeArea");
        foreach (Transform child in safe)
        {
            if (child.name.EndsWith("Panel") && child.name != "GameplayHUD") child.gameObject.SetActive(false);
        }
        safe.Find("GameplayHUD").gameObject.SetActive(true);
        var pause = (RectTransform)safe.Find("GameplayHUD/Pause");
        foreach (var size in sizes)
        {
            var safePixels = new Rect(24, 12, size.x - 48, size.y - 24);
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, safePixels });
            var layout = root.GetComponent<BeachHUDLayout>();
            layout.Refresh();
            call(fixture, "Layout");
            check(pause.rect.width == 112f && pause.rect.height == 112f, size + " pause artwork is112 square reference units");
            var rect = pixels(fixture, pause);
            check(safePixels.Contains(rect.min) && safePixels.Contains(rect.max), size + " enlarged pause remains inside the safe area");
            check(!rect.Overlaps(pixels(fixture, (RectTransform)safe.Find("WalletBackdrop")))
                && !pixels(fixture, (RectTransform)safe.Find("GameplayHUD/WaveBackdrop")).Overlaps(pixels(fixture, (RectTransform)safe.Find("WalletBackdrop"))),
                size + " pause, wallet and task bar remain separate");
            ((Camera)field(fixture, "Camera")).Render();
            bool hit = true;
            foreach (var point in new[] { rect.center, rect.min + new Vector2(4f, 4f), rect.max - new Vector2(4f, 4f) })
            {
                var target = (GameObject)fixtureType.GetMethod("Raycast").Invoke(fixture, new object[] { point });
                hit &= target != null && target.GetComponentInParent<UnityEngine.UI.Button>() == pause.GetComponent<UnityEngine.UI.Button>();
            }
            check(hit, size + " enlarged pause image and corners receive real UI raycasts");
            capture(fixture, "Pause-" + size.x + "x" + size.y);
        }
    }
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines("Docs/Testing/ShopChapterPause-20261029/chapter-pause-latest.txt", report.ToArray());
return new { checks = report.Count, failed = failed };
