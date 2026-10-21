using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class BeachOverhaulValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static T One<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    private static int checks;

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException("Overhaul: " + message);
        checks++;
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Validate in Edit Mode only.");
        return BeachValidationStorageScope.Run(Isolated);
    }

    private static string Isolated()
    {
        checks = 0;
        var signatures = new HashSet<string>();
        for (int c = 1; c <= 25; c++)
        {
            string signature = string.Join("|", Enumerable.Range(1, 3).Select(w =>
            {
                var s = BeachStageCatalog.Get(c, w);
                return s.Mission + "," + s.Count + "," + s.Seconds + "," + s.Deadline + "," + s.Rules + "," + s.Radius;
            }));
            Check(signatures.Add(signature), "Distinct chapter contract " + c);
            for (int w = 1; w <= 3; w++)
            {
                var s = BeachStageCatalog.Get(c, w);
                Check(
                    s.Count <= 5 && s.Deadline <= 150 && s.Seconds <= (s.Mission == BeachMissionType.Survive || s.Mission == BeachMissionType.Defend ? 210 : 40),
                    "Stage budget " + c + "/" + w
                );
                if (w == 3 && BeachChapterCatalog.Get(c).BossTier > 0)
                {
                    Check(s.Mission == BeachMissionType.Eliminate, "Boss completion waits for death " + c);
                }
            }
        }

        var characters = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        foreach (string name in new[] {
            "mission-cargo",
            "barrel",
            "ammo-case",
            "medical-case",
            "enemy-generator",
            "relay-terminal",
            "supply-depot"
        })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachOverhaulSetup.Content + name + ".prefab");
            Check(prefab != null && prefab.transform.localScale == Vector3.one, "Metre-scale prop root " + name);
            var rs = prefab.GetComponentsInChildren<Renderer>();
            var bounds = rs[0].bounds;
            foreach (var renderer in rs)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            Check(bounds.size.x < 3 && bounds.size.y < 3 && bounds.size.z < 3 && bounds.size.y > 0.1f, "Prop geometry budget " + name);
        }

        foreach (var entry in characters.characters)
        {
            Check(BeachCharacterBinding.Compatible(entry.playerPrefab), "Compatible player " + entry.id);
            var a = entry.playerPrefab.GetComponent<Animator>();
            Check(a.avatar != null && a.avatar.isHuman && a.avatar.isValid, "Humanoid " + entry.id);
            if (entry.id == "polyart")
            {
                Check(AssetDatabase.GetAssetPath(entry.playerPrefab) == BeachCharacterRevisionSetup.Robot, "Original robot retained");
            }
            else
            {
                var lod = entry.playerPrefab.GetComponent<LODGroup>();
                Check(lod != null && lod.GetLODs().Length == 1, "Moderate anime character detail level " + entry.id);
                var levels = lod.GetLODs();
                int high = levels[0].renderers.Sum(r => (r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>().sharedMesh).triangles.Length / 3);
                Check(high > 10000 && high <= 80000, "Supplied character geometry budget " + entry.id + " " + high);
            }

            var combat = entry.playerPrefab.GetComponent<PlayerCombat>();
            Check(Get<Transform>(combat, "firePoint").IsChildOf(entry.playerPrefab.transform), "Owned muzzle " + entry.id);
        }

        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var owner = One<BeachRunController>(battle);
        var original = owner.GetComponent<BeachChapterMission>();
        var host = new GameObject("Overhaul validation mission");
        var avatar = new GameObject("Overhaul validation avatar");
        var hp = avatar.AddComponent<Health>();
        hp.ResetHealth();
        var origin = Get<PlayerController>(owner, "player").transform.position;
        var mission = host.AddComponent<BeachChapterMission>();
        mission.Configure(
            Get<EnemyDirector>(owner, "director"),
            avatar.transform,
            hp,
            Get<PlayerWaterRefuge>(owner, "waterRefuge"),
            Get<PlayerCombat>(owner, "combat")
        );
        foreach (string name in new[] {
            "escortRoutes",
            "escortMarkerMaterial",
            "objectiveMarkerMaterial",
            "objectiveFont",
            "ammoBoxPrefab",
            "medicalBoxPrefab"
        })
        {
            typeof(BeachChapterMission).GetField(name, Hidden).SetValue(mission, typeof(BeachChapterMission).GetField(name, Hidden).GetValue(original));
        }

        try
        {
            for (int c = 1; c <= 25; c++)
            {
                for (int w = 1; w <= 3; w++)
                {
                    avatar.transform.position = origin;
                    mission.Begin(c, w);
                    Check(string.IsNullOrEmpty(mission.FailureReason), "Mission resources " + c + "/" + w);
                    if (BeachStageCatalog.Get(c, w).Has(BeachStageRule.ChainReaction))
                    {
                        var barrels = Get<List<BeachInteractiveProp>>(mission, "props").Where(p => p.PropKind == BeachInteractiveProp.Kind.PowderBarrel).ToArray();
                        Check(
                            barrels.Any(a => barrels.Any(b => a != b && (a.transform.position - b.transform.position).sqrMagnitude < 49f)),
                            "Connected explosive barrels " + c + "/" + w
                        );
                    }

                    NavMeshHit nav;
                    Check(NavMesh.SamplePosition(origin, out nav, 8, NavMesh.AllAreas), "Origin navmesh");
                    foreach (var item in Get<List<GameObject>>(mission, "objectiveObjects"))
                    {
                        var path = new NavMeshPath();
                        Check(
                            NavMesh.CalculatePath(nav.position, item.transform.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
                            "Reachable objective " + c + "/" + w
                        );
                    }
                }
            }

            avatar.transform.position = origin;
            mission.Begin(3, 2);
            var cargo = Get<List<GameObject>>(mission, "objectiveObjects");
            typeof(BeachChapterMission).GetMethod("RegisterPickup", Hidden).Invoke(mission, new object[] { cargo[0].GetComponent<BeachMissionPickup>() });
            Check(!mission.ObjectiveComplete && mission.ObjectiveStatus.Contains("送回"), "Pickup requires delivery");
            var cp = new BeachChapterCheckpoint {
                chapter = 3,
                wave = 2
            };
            mission.CaptureProgress(cp);
            Check(cp.cargoCarried && cp.objectiveDone == 0, "Carried checkpoint");
            mission.Begin(3, 2);
            mission.RestoreProgress(cp);
            Check(mission.ObjectiveStatus.Contains("送回"), "Carried state restored");
            avatar.transform.position = Get<Vector3>(mission, "depotPosition");
            mission.Tick(0.1f);
            mission.CaptureProgress(cp);
            Check(cp.objectiveDone == 1 && !cp.cargoCarried && !mission.ObjectiveComplete, "Depositing counts once");
            mission.Tick(0.1f);
            mission.CaptureProgress(cp);
            Check(cp.objectiveDone == 1, "Cannot duplicate delivery");
            avatar.transform.position = origin;
            mission.Begin(3, 3);
            mission.Tick(81);
            Check(!string.IsNullOrEmpty(mission.FailureReason) && !mission.ObjectiveComplete, "Deadline fails later-chapter route");
            avatar.transform.position = origin;
            mission.Begin(1, 3);
            mission.Tick(71);
            Check(
                string.IsNullOrEmpty(mission.FailureReason) && !mission.ObjectiveComplete,
                "Opening route teaches navigation without a time limit"
            );
            avatar.transform.position = origin;
            mission.Begin(2, 2);
            var defense = Get<Health>(mission, "defenseHealth");
            defense.TakeDamage(10000);
            Check(!string.IsNullOrEmpty(mission.FailureReason), "Destroying protected target fails");
            avatar.transform.position = origin;
            mission.Begin(1, 3);
            for (int i = 0; i < 2; i++)
            {
                avatar.transform.position = mission.ObjectivePosition;
                mission.Tick(0.1f);
            }

            Check(mission.ObjectiveComplete, "Route checkpoints finish in order");
        }
        finally
        {
            mission.End();
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(avatar);
        }

        using (var fixture = new BeachPhoneUIValidation.Fixture(false))
        {
            var view = fixture.Root.GetComponent<BeachRunUI>();
            var run = new BeachRunModel();
            run.Begin(3);
            view.Show(run, new BeachProgress(100), new BeachUpgrade[3]);
            foreach (var resolution in new[] {
                new Vector2Int(1280, 720),
                new Vector2Int(1920, 1080),
                new Vector2Int(2400, 1080),
                new Vector2Int(1440, 1080)
            })
            {
                fixture.Resize(resolution.x, resolution.y, new Rect(32, 24, resolution.x - 64, resolution.y - 24));
                fixture.Layout();
                var hud = fixture.Safe.Find("GameplayHUD");
                var bands = new[] { "HealthPanel", "CombatHUD", "AdventureHUD/ProgressPanel", "AdventureHUD/XPTrack" }.Select(p => fixture.Pixels((RectTransform)hud.Find(p))).ToArray();
                var dock = bands.Aggregate((a, b) => Rect.MinMaxRect(
                    Mathf.Min(a.xMin, b.xMin),
                    Mathf.Min(a.yMin, b.yMin),
                    Mathf.Max(a.xMax, b.xMax),
                    Mathf.Max(a.yMax, b.yMax)
                ));
                Check(Mathf.Abs(dock.center.x - resolution.x * 0.5f) < 2, "Bottom dock centered " + resolution);
                for (int i = 0; i < bands.Length; i++)
                {
                    Check(bands[i].yMax < resolution.y * 0.32f, "Bottom centre HUD " + resolution);
                    for (int j = i + 1; j < bands.Length; j++)
                    {
                        Check(!bands[i].Overlaps(bands[j]), "Separate HUD cards " + resolution);
                    }
                }
            }
        }

        foreach (var scene in new[] {
            battle,
            SceneManager.GetSceneByPath(BeachHubSetup.HubPath)
        })
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                Check(
                    root.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)) == 0,
                    "No missing scripts " + root.name
                );
            }
        }

        return checks + " overhaul checks passed: 75 stages, reachable targets, cargo/save/deadline/defense logic, rigs and HUD at four aspect ratios.";
    }

    [Serializable]
    private sealed class Prefs
    {
        public string[] keys;
        public string[] values;
        public bool[] exists;
    }

    public static string BackupPrefs()
    {
        var keys = new[] {
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey,
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey
        };
        var prefs = new Prefs {
            keys = keys,
            values = keys.Select(k => PlayerPrefs.GetString(k, "")).ToArray(),
            exists = keys.Select(k => PlayerPrefs.HasKey(k)).ToArray()
        };
        System.IO.Directory.CreateDirectory(".utmp/overhaul-qa");
        System.IO.File.WriteAllText(".utmp/overhaul-qa/prefs.json", JsonUtility.ToJson(prefs));
        return "Four save snapshots backed up for Play Mode QA";
    }

    public static string RestorePrefs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop play first");
        var p = JsonUtility.FromJson<Prefs>(System.IO.File.ReadAllText(".utmp/overhaul-qa/prefs.json"));
        for (int i = 0; i < p.keys.Length; i++)
        {
            if (p.exists[i])
            {
                PlayerPrefs.SetString(p.keys[i], p.values[i]);
            }
            else
            {
                PlayerPrefs.DeleteKey(p.keys[i]);
            }
        }

        PlayerPrefs.Save();
        Check(
            p.keys.Select((k, i) => PlayerPrefs.HasKey(k) == p.exists[i] && PlayerPrefs.GetString(k, "") == p.values[i]).All(x => x),
            "Exact player save restoration"
        );
        return "Four save snapshots restored byte-for-byte";
    }
}
