using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using TMPro;

public static class ValidateMenuAmmo
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<string> log = new List<string>();

    private static T Get<T>(object o, string n) => (T)o.GetType().GetField(n, Hidden).GetValue(o);

    private static void Set(object o, string n, object v) => o.GetType().GetField(n, Hidden).SetValue(o, v);

    private static object Call(object o, string n, params object[] args) => o.GetType().GetMethod(n, Hidden).Invoke(o, args);

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        log.Add("PASS " + name);
    }

    private static object Fixture(bool menu) => Activator.CreateInstance(
        typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic),
        new object[] { menu });

    private static GameObject Root(object fixture) => (GameObject)fixture.GetType().GetField("Root").GetValue(fixture);

    private static void Layout(object f) => f.GetType().GetMethod("Layout").Invoke(f, null);

    private static Rect Pixels(object f, RectTransform rect) => (Rect)f.GetType().GetMethod("Pixels").Invoke(f, new object[] { rect });

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log.Clear();
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        bool developer = EditorUserBuildSettings.development;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        string[] keys = {
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey,
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey
        };
        var snapshots = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
        var source = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool loaded = source.isLoaded;
        using (new BeachValidationStorageScope())
        {
            try
            {
                EditorUserBuildSettings.development = false;
                BeachTouchHitArea.SuspendEditorRefresh = true;
                var memory = new BeachEconomyValidation.Memory();
                BeachPlatformStorage.EditorValidationStorage = memory;
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 300, crystals: 30, characters: 4095));
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { selectedCharacter = "casual", tutorialCompleted = true });
                object menuFixture = Fixture(true);
                try
                {
                    var menu = Root(menuFixture).GetComponent<BeachMainMenu>();
                    Call(menu, "Start");
                    for (int i = 0; i < menu.Characters.characters.Length; i++)
                    {
                        var entry = menu.Characters.characters[i];
                        if (!entry.Available) continue;
                        Check(
                            AssetDatabase.GetAssetPath(entry.portrait) == "Assets/UI/Beach/Portraits/" + entry.id + "Idle.png",
                            entry.id + " uses generated unarmed Idle portrait"
                        );
                        Check(
                            menu.PurchaseCharacter(i) && Get<UnityEngine.UI.Image>(menu, "heroPortrait").sprite == entry.portrait,
                            entry.id + " selected portrait reaches home view"
                        );
                    }

                    menu.PurchaseCharacter(4);
                    Resize(menuFixture, 1600, 900);
                    Capture(menuFixture, "Home-IronGuard.png");
                    menu.PurchaseCharacter(BeachCharacterCatalog.DefaultIndex);
                    Layout(menuFixture);
                    Capture(menuFixture, "Home-Casual.png");
                }
                finally
                {
                    ((IDisposable)menuFixture).Dispose();
                }

                if (!loaded)
                {
                    source = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
                }

                object fixture = Fixture(false);
                try
                {
                    var view = Root(fixture).GetComponent<BeachRunUI>();
                    var host = new GameObject("Ammo reward validation");
                    var owner = host.AddComponent<BeachRunController>();
                    var director = host.AddComponent<EnemyDirector>();
                    var ads = host.AddComponent<BeachRewardedAds>();
                    var actor = new GameObject("Ammo reward player");
                    var player = actor.AddComponent<PlayerController>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var hp = actor.GetComponent<Health>();
                    var input = actor.AddComponent<PlayerInputRouter>();
                    Call(combat, "Awake");
                    combat.BindInput(input);
                    player.BindInput(input);
                    hp.RestoreChapterHealth(130, 130);
                    combat.RestoreAmmo(0, 0);
                    var bank = new BeachProgress(coins: 0, crystals: 2);
                    var rewards = new BeachRewardService(bank, p => true);
                    rewards.BeginRun();
                    Set(owner, "player", player);
                    Set(owner, "combat", combat);
                    Set(owner, "playerHealth", hp);
                    Set(owner, "input", input);
                    Set(owner, "director", director);
                    Set(owner, "view", view);
                    Set(owner, "ads", ads);
                    Set(owner, "progress", bank);
                    Set(owner, "rewards", rewards);
                    Set(owner, "profile", new BeachProfile { selectedCharacter = "casual", tutorialCompleted = true });
                    Set(owner, "initialized", true);
                    Set(owner, "started", true);
                    Set(owner, "initialTimeScale", 1f);
                    Set(owner, "useStandaloneHub", false);
                    Set(ads, "placeholderOnly", false);
                    Set(ads, "adUnitId", "validation-only");
                    view.Bind(owner);
                    owner.Run.Begin(2);
                    Call(owner, "Present");
                    Check(
                        owner.OpenSupply() && owner.Run.Phase == BeachRunPhase.Supply && Time.timeScale == 0,
                        "Depleted ammo opens paused supply modal"
                    );
                    var purchase = Get<UnityEngine.UI.Button[]>(view, "supplyButtons")[0];
                    var watch = Get<UnityEngine.UI.Button>(view, "supplyAdButton");
                    Check(
                        purchase.gameObject.activeSelf && !purchase.interactable && watch.gameObject.activeSelf && watch.interactable,
                        "Zero coins disables 100-coin option but keeps watch-ad option available"
                    );
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        Resize(fixture, size.x, size.y);
                        view.ShowSupply(combat, hp, null, "备弹 +" + BeachEconomy.AmmoRefillAmount + " · 100 金币 · 当前 0 金币", true, 0, 2);
                        Layout(fixture);
                        Rect left = Pixels(fixture, (RectTransform)purchase.transform);
                        Rect right = Pixels(fixture, (RectTransform)watch.transform);
                        Check(
                            left.xMax < right.xMin && Mathf.Abs(left.center.y - right.center.y) < 1,
                            "Coin and ad options are adjacent without overlap: " + size
                        );
                        foreach (var button in new[] { purchase, watch })
                        {
                            var text = button.GetComponentInChildren<TextMeshProUGUI>();
                            text.ForceMeshUpdate();
                            Check(!text.isTextOverflowing, button.name + " text fits " + size);
                        }

                        if (size.x == 1600)
                        {
                            Capture(fixture, "EmptyAmmo-CoinAndAd.png");
                        }
                    }

                    Action<int, int, int, bool> complete = (token, chapter, wave, watched) => Call(owner, "CompleteAmmoReward", token, chapter, wave, watched);
                    int t = rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);
                    view.ShowRewardAd(ads, "完整观看 · 备弹 +" + BeachEconomy.AmmoRefillAmount);
                    Check(
                        !owner.CanRequestAmmoReward && rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay) == 0,
                        "One pending video request at a time"
                    );
                    complete(t, 2, 1, false);
                    Check(
                        combat.TotalAmmo == 0 && bank.Coins == 0 && owner.Run.Phase == BeachRunPhase.Supply,
                        "Incomplete video grants nothing and leaves refill choices"
                    );
                    t = rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);
                    view.ShowRewardAd(ads, "完整观看 · 备弹 +" + BeachEconomy.AmmoRefillAmount);
                    owner.CloseAd();
                    complete(t, 2, 1, true);
                    Check(combat.TotalAmmo == 0 && bank.Coins == 0, "Cancelled video ignores a late successful callback");
                    t = rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);
                    view.ShowRewardAd(ads, "完整观看 · 备弹 +" + BeachEconomy.AmmoRefillAmount);
                    complete(t, 2, 1, true);
                    Check(
                        combat.ReserveAmmo == BeachEconomy.AmmoRefillAmount && bank.Coins == 0 && bank.Crystals == 2 && owner.Run.Phase == BeachRunPhase.Combat && input.GameplayEnabled,
                        "Verified callback grants same reserve refill free and resumes gameplay"
                    );
                    complete(t, 2, 1, true);
                    Check(combat.ReserveAmmo == BeachEconomy.AmmoRefillAmount, "Duplicate verified callback cannot grant twice");
                    combat.RestoreAmmo(0, 0);
                    owner.OpenSupply();
                    complete(t, 2, 1, true);
                    Check(combat.TotalAmmo == 0, "Old token cannot refill a later depletion");
                    t = rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);
                    complete(t, 3, 1, true);
                    Check(combat.TotalAmmo == 0, "Wrong chapter callback cannot grant ammo");
                    rewards.Cancel();
                    t = rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);
                    hp.RestoreChapterHealth(130, 0);
                    complete(t, 2, 1, true);
                    Check(combat.TotalAmmo == 0, "Dead player cannot receive stale ammo reward");
                    rewards.Cancel();
                    hp.RestoreChapterHealth(130, 130);
                    bank.AddCoins(100);
                    view.ShowSupply(combat, hp, null, "当前 100 金币", true, 100, 2);
                    purchase.onClick.Invoke();
                    Check(
                        combat.ReserveAmmo == BeachEconomy.AmmoRefillAmount && bank.Coins == 0 && owner.Run.Phase == BeachRunPhase.Combat,
                        "Existing 100-coin purchase still works through actual button click"
                    );
                    combat.RestoreAmmo(0, 0);
                    owner.OpenSupply();
                    view.ShowSupply(combat, hp, null, "普通补给", false, 0, 2);
                    Check(!watch.gameObject.activeSelf, "Ammo ad option stays limited to depleted-ammo modal");
                    Check(
                        !rewards.ReviveUsed && !rewards.RerollUsed && !rewards.ResultUsed,
                        "Ammo video does not spend other reward quotas"
                    );
                }
                finally
                {
                    ((IDisposable)fixture).Dispose();
                }

                Check(
                    snapshots.SequenceEqual(keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null)),
                    "Real user save data unchanged"
                );
                string report = log.Count + " home portrait / ammo reward / UI checks passed.\n" + string.Join("\n", log);
                File.WriteAllText("Docs/Testing/MenuAmmoGraph-20261020/MenuAmmo.txt", report);
                return report.Split('\n')[0];
            }
            catch (Exception e)
            {
                File.WriteAllText("Docs/Testing/MenuAmmoGraph-20261020/MenuAmmoFailure.txt", e + "\n" + string.Join("\n", log));
                throw;
            }
            finally
            {
                EditorUserBuildSettings.development = developer;
                BeachTouchHitArea.SuspendEditorRefresh = refresh;
                UnityEngine.Random.state = random;
                SceneManager.SetActiveScene(original);
                if (!loaded && source.isLoaded)
                {
                    EditorSceneManager.CloseScene(source, true);
                }
            }
        }
    }

    private static void Resize(object f, int width, int height) => f.GetType().GetMethod("Resize").Invoke(f, new object[] { width, height, new Rect(0, 0, width, height) });

    private static void Capture(object f, string file)
    {
        var camera = (Camera)f.GetType().GetField("Camera").GetValue(f);
        var target = (RenderTexture)f.GetType().GetProperty("Texture").GetValue(f);
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes("Docs/Testing/MenuAmmoGraph-20261020/" + file, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
