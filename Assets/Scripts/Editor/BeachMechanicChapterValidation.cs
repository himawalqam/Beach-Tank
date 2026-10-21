using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Real mission props and Health in Edit Mode; never runs player input or writes player saves.
/// </summary>
public static class BeachMechanicChapterValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Read<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temporary);
        var host = new GameObject("Chapter mechanism validation");
        var avatar = new GameObject("Validation avatar");
        var shell = new GameObject("Validation boss shell");
        try
        {
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var player = Read<PlayerController>(source, "player");
            avatar.transform.position = player.transform.position;
            var hp = avatar.AddComponent<Health>();
            hp.ResetHealth();
            var mission = host.AddComponent<BeachChapterMission>();
            mission.Configure(null, avatar.transform, hp, Read<PlayerWaterRefuge>(source, "waterRefuge"));
            foreach (var name in new[] { "townLayout", "objectiveMarkerMaterial", "objectiveFont" })
            {
                typeof(BeachChapterMission).GetField(name, Hidden).SetValue(mission, Read<object>(source.GetComponent<BeachChapterMission>(), name));
            }

            check(
                BeachStageCatalog.Get(1, 1).Mission == BeachMissionType.Secure && BeachStageCatalog.Get(1, 2).Mission == BeachMissionType.Deliver && BeachStageCatalog.Get(1, 3).Mission == BeachMissionType.Survive,
                "Opening combines captures, cargo and a short survival exam"
            );
            BeachCampaignPacingValidation.Missions(mission, avatar, check);
            mission.Begin(4, 1);
            var targets = Read<List<GameObject>>(mission, "objectiveObjects");
            check(targets.Count == 2 && targets.All(t => t.GetComponent<Health>() != null), "Two real demolition targets");
            var barrels = host.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachInteractiveProp>()).Where(p => p.PropKind == BeachInteractiveProp.Kind.PowderBarrel).ToArray();
            foreach (var target in targets.ToArray())
            {
                var barrel = barrels.FirstOrDefault(p => p.gameObject.activeSelf && Vector3.Distance(p.transform.position, target.transform.position) < 6f);
                check(barrel != null, "Each demolition target has an accessible explosive alternative");
                barrel.TakeDamage(100f);
                check(target.GetComponent<Health>().IsDead, "Actual barrel explosion destroys facility");
            }

            check(mission.ObjectiveComplete, "Barrel destruction finishes mission objective");
            mission.Begin(4, 2);
            var pickups = Read<List<GameObject>>(mission, "objectiveObjects").ToArray();
            foreach (var pickup in pickups)
            {
                typeof(BeachChapterMission).GetMethod("RegisterPickup", Hidden).Invoke(mission, new object[] { pickup.GetComponent<BeachMissionPickup>() });
                check(mission.IsExplosiveCargo, "Cargo disables Dash");
                avatar.transform.position = Read<Vector3>(mission, "depotPosition");
                mission.Tick(0.01f);
                check(!mission.IsExplosiveCargo, "Delivery restores Dash");
            }

            check(mission.ObjectiveComplete, "Two deliveries finish cargo stage");
            mission.End();
            for (int wave = 1; wave <= 2; wave++)
            {
                check(BeachOperationPlan.HasBeam(BeachStageCatalog.Get(5, wave).Operation), "Chapter 5 teaches single guided artillery");
            }

            check(
                BeachStageCatalog.Get(5, 3).Operation == BeachOperationKind.Commander,
                "Chapter 5 final objective remains defeat commander"
            );
            check(
                BeachChapterCatalog.Get(4).BossTier == 1 && BeachChapterCatalog.Get(5).BossTier == 0,
                "Chapter 4 examines shell; chapter 5 examines artillery commander"
            );
            var boss = shell.AddComponent<BeachBossController>();
            typeof(BeachBossController).GetField("<Tier>k__BackingField", Hidden).SetValue(boss, 1);
            check(boss.ArmorClosed && boss.DirectDamageFactor == 0.3f, "Closed shell reduces direct bullets");
            boss.BreakArmor();
            check(!boss.ArmorClosed && boss.DirectDamageFactor == 1f, "Breaking shell opens actual damage window");
            return checks + " chapter mechanism checks passed in Edit Mode; runtime play feel awaits user testing.";
        }
        finally
        {
            var mission = host.GetComponent<BeachChapterMission>();
            if (mission != null)
            {
                mission.End();
            }

            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(avatar);
            UnityEngine.Object.DestroyImmediate(shell);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
    }
}
