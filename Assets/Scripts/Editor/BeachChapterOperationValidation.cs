using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Risk-based Edit Mode checks against real mission props, damage and navigation.</summary>
public static class BeachChapterOperationValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static void Invoke(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);
    public static string Run() => BeachValidationStorageScope.Run(Validate);
    private static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        Action<bool,string> check = (ok, label) => { if (!ok) throw new InvalidOperationException(label); log.Add("PASS " + label); };
        var saved = SceneManager.GetActiveScene(); var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity"); bool opened = !battle.isLoaded;
        if (opened) battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        var host = new GameObject("Operation validation"); var avatar = new GameObject("Operation avatar"); var directorRoot = new GameObject("Operation director");
        var fixtures = new List<GameObject>();
        try
        {
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var sourceMission = source.GetComponent<BeachChapterMission>(); var sourceDirector = Get<EnemyDirector>(source, "director");
            var director = directorRoot.AddComponent<EnemyDirector>();
            foreach(var field in typeof(EnemyDirector).GetFields(Hidden))if(field.IsDefined(typeof(SerializeField),false))field.SetValue(director,field.GetValue(sourceDirector));
            var hp = avatar.AddComponent<Health>(); hp.ResetHealth(); avatar.transform.position = Get<PlayerController>(source, "player").transform.position;
            director.BindPlayer(avatar.transform);
            var mission = host.AddComponent<BeachChapterMission>();
            foreach(var field in typeof(BeachChapterMission).GetFields(Hidden))if(field.IsDefined(typeof(SerializeField),false))field.SetValue(mission,field.GetValue(sourceMission));
            check(Get<BeachTownLayout>(mission,"townLayout")==Get<BeachTownLayout>(sourceMission,"townLayout"),"Fixture uses exact authored town layout, not fallback placement");
            mission.Configure(director, avatar.transform, hp, Get<PlayerWaterRefuge>(source, "waterRefuge"));
            Action<int,int> begin = (chapter, wave) => { director.ClearEncounter(); director.SetStage(chapter, wave); mission.Begin(chapter, wave); director.BeginEncounter(3, 0, 0); mission.ApplyOperationEncounterState(); };
            Func<BeachEncounterRole,bool,EnemyAI> spawn = (role, boss) =>
            {
                var prefab = boss ? Get<GameObject[]>(sourceDirector, "bossPrefabs")[2] : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Shooter.prefab");
                var go = UnityEngine.Object.Instantiate(prefab); fixtures.Add(go); go.transform.position = avatar.transform.position;
                // Initialize dependencies without subscribing the runtime animation/deferred-destruction callbacks.
                var ai = go.GetComponent<EnemyAI>(); Invoke(ai, "Awake"); go.GetComponent<Health>().ResetHealth(); ai.ConfigureTarget(avatar.transform, null);
                if (boss) { var controller = go.GetComponent<BeachBossController>(); if (controller == null) controller = go.AddComponent<BeachBossController>(); controller.Configure(3, avatar.transform, null, director, 25); }
                var listeners = Get<Delegate>(director, "MissionEnemySpawned"); check(listeners != null, "Director owns mission spawn subscription"); listeners.DynamicInvoke(ai, role); return ai;
            };
            var layout = Get<BeachTownLayout>(sourceMission, "townLayout"); var water = Get<PlayerWaterRefuge>(source, "waterRefuge").WaterZone;
            NavMeshHit origin; check(NavMesh.SamplePosition(avatar.transform.position, out origin, 8f, NavMesh.AllAreas), "Real scene start lies on NavMesh");
            foreach (int chapter in new[] {5,6,8,25})
            {
                mission.ResetOperationCampaign(chapter, null);
                for (int wave = 1; wave <= 3; wave++)
                {
                    begin(chapter, wave); check(string.IsNullOrEmpty(mission.FailureReason), "Required points created: " + chapter + "/" + wave);
                    foreach (var prop in Get<List<GameObject>>(mission, "objectiveObjects"))
                    {
                        var path = new NavMeshPath(); check(NavMesh.CalculatePath(origin.position, prop.transform.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && water.IsDryGround(prop.transform.position, 1f), "Full dry path to " + chapter + "/" + wave + " " + prop.name);
                    }
                    foreach (var entry in BeachOperationPlan.Encounter(mission.Operation.Kind).Where(e => e.Role == BeachEncounterRole.Saboteur))
                    {
                        var station = Get<Transform>(mission, "operationStation"); var gate = layout.Route(chapter,wave).gates[entry.Lane]; NavMeshHit start;
                        var path = new NavMeshPath(); check(NavMesh.SamplePosition(gate.transform.position, out start, 5f, NavMesh.AllAreas) && NavMesh.CalculatePath(start.position, station.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete, "Saboteur lane reaches station " + entry.Lane);
                    }
                }
            }
            // The real warning locks once; the real receiver accepts beams and rejects bullets.
            mission.ResetOperationCampaign(5, null); begin(5,1); avatar.transform.position = layout.Stage(1).center;
            mission.Tick(3.1f); var strike = Get<BeachGuidedStrike>(mission,"operationStrike"); Vector3 locked = strike.Point;
            check(strike.Phase == BeachStrikePhase.Locked, "Single beam has a full lock/escape phase");
            avatar.transform.position += Vector3.right * 6f; mission.Tick(.2f); check(strike.Point == locked, "Locked beam stops following player");
            mission.Tick(1.3f); check(mission.Operation.Dodged && !mission.ObjectiveComplete, "Dodge alone cannot skip manual tutorial signal");
            avatar.transform.position = Get<Transform>(mission,"operationSignal").position; check(mission.TryInteract() && mission.ObjectiveComplete, "Tutorial signal completes real first stage");
            begin(5,2); var capacitor = mission.OperationTargets[0]; float durability = capacitor.CurrentHealth; capacitor.TakeDamage(10000f);
            check(capacitor.CurrentHealth == durability && !mission.ObjectiveComplete, "Bullets cannot destroy required beam capacitor");
            var emitter = Get<Transform>(mission,"operationEmitter"); check(emitter.GetComponentsInChildren<Collider>().All(c=>!c.enabled), "Unique beam source cannot be shot away");
            avatar.transform.position = capacitor.transform.position; mission.Tick(3.1f); avatar.transform.position += Vector3.right*6f; mission.Tick(1.5f);
            check(mission.ObjectiveComplete && !capacitor.ReceiveBeam(strike.Identity), "Real released beam hits opt-in capacitor and completes exactly once");
            begin(5,3); var commander = spawn(BeachEncounterRole.Commander, false).GetComponent<Health>(); commander.TakeDamage(10000f);
            check(!commander.IsDead, "Commander rejects damage before ceasefire"); mission.OperationTargets[0].ReceiveBeam(2); commander.TakeDamage(180f);
            check(commander.IsDead && mission.ObjectiveComplete, "Real commander dies only inside damage window");
            // Medicine uses an explicit interaction and can be put down and recovered.
            mission.ResetOperationCampaign(6,null); begin(6,1); avatar.transform.position = Get<Transform>(mission,"operationCargo").position;
            check(mission.TryInteract() && mission.Operation.Carrying, "Medicine interaction picks up real cargo");
            avatar.transform.position += Vector3.right; check(mission.TryInteract() && !mission.Operation.Carrying && mission.TryInteract(), "Cargo can be dropped and recovered on dry NavMesh");
            avatar.transform.position = Get<Transform>(mission,"operationStation").position; check(mission.TryInteract() && mission.ObjectiveComplete, "Explicit station delivery completes medicine");
            begin(6,2); var ordinary = spawn(BeachEncounterRole.None,false);
            check(ordinary.GetComponent<BeachOperationEnemy>() == null && Get<Transform>(ordinary,"playerTarget") == avatar.transform, "Ordinary enemies retain player responsibility");
            var sab = spawn(BeachEncounterRole.Saboteur,false); sab.GetComponent<Health>().TakeDamage(10000f);
            check(mission.Operation.Interceptions == 1 && !mission.ObjectiveComplete, "First actual death advances one interception");
            sab.GetComponent<Health>().TakeDamage(10000f); check(mission.Operation.Interceptions == 1, "Repeated death damage cannot double count");
            var escaped = spawn(BeachEncounterRole.Saboteur,false); escaped.transform.position = Get<Transform>(mission,"operationStation").position; escaped.GetComponent<BeachOperationEnemy>().Tick(1.9f);
            check(mission.Operation.StationIntegrity == 66f && mission.Operation.Interceptions == 1, "Unintercepted saboteur damages station exactly once");
            avatar.transform.position = Get<Transform>(mission,"operationStation").position; check(mission.TryInteract() && mission.Operation.StationIntegrity == 100f, "Station offers explicit free repair");
            spawn(BeachEncounterRole.Saboteur,false).GetComponent<Health>().TakeDamage(10000f); check(mission.ObjectiveComplete, "Early second interception completes without waiting for timer");
            begin(6,3); spawn(BeachEncounterRole.Saboteur,false).GetComponent<Health>().TakeDamage(10000f); check(!mission.ObjectiveComplete, "Final interception still requires evacuation signal");
            avatar.transform.position = Get<Transform>(mission,"operationSignal").position; check(mission.TryInteract() && mission.ObjectiveComplete, "Manual rescue signal completes chapter");
            begin(6,2);
            for(int i=0;i<3;i++) { var attacker=spawn(BeachEncounterRole.Saboteur,false);attacker.transform.position=Get<Transform>(mission,"operationStation").position;attacker.GetComponent<BeachOperationEnemy>().Tick(1.9f); }
            mission.Tick(.1f); check(mission.Operation.Failed && !string.IsNullOrEmpty(mission.FailureReason), "Three real successful sabotages trigger clear station failure");
            var failedCheckpoint=new BeachChapterCheckpoint {chapter=6,wave=2};mission.CaptureProgress(failedCheckpoint);begin(6,2);mission.RestoreProgress(failedCheckpoint);
            check(!mission.Operation.Failed && mission.Operation.StationIntegrity==100f && !mission.ObjectiveComplete,"Failed station checkpoint retries only current short node with repaired station");
            // Both tower choices produce actual, persistent consequences and finish the core.
            foreach (int first in new[] {0,1})
            {
                mission.ResetOperationCampaign(8,null); begin(8,1); avatar.transform.position = layout.Stage(2).center; mission.Tick(3.1f);
                mission.OperationTargets[first].TakeDamage(10000f); check(mission.ObjectiveComplete, "Tower choice completes via actual damage: " + first);
                check(first == 0 ? !mission.HazardTelegraphing : director.OperationReinforcementsStopped && !director.TryAddMissionPressure(2), "Chosen threat source really stops: " + first);
                var checkpoint = new BeachChapterCheckpoint {chapter=8,wave=1,upgradePending=true}; mission.End(); mission.CaptureOperation(checkpoint);
                check(checkpoint.Valid, "Completed-stage operation checkpoint remains valid"); mission.ResetOperationCampaign(8,checkpoint);
                var upgraded = new BeachChapterCheckpoint {chapter=8,wave=1,upgradePending=true}; mission.CaptureOperation(upgraded); check(upgraded.operationCampaign == checkpoint.operationCampaign, "Reloading upgrade panel retains facility choice before next stage");
                begin(8,2); check(!mission.OperationTargets[first].gameObject.activeSelf, "Destroyed tower stays disabled in second stage");
                mission.OperationTargets[1-first].TakeDamage(10000f); check(mission.ObjectiveComplete, "Remaining tower completes opposite route");
                begin(8,3); var core = mission.OperationTargets[0]; core.TakeDamage(10000f); check(!mission.ObjectiveComplete, "Core ignores damage while commander shield is active");
                spawn(BeachEncounterRole.Commander,false).GetComponent<Health>().TakeDamage(10000f);
                Physics.SyncTransforms(); RaycastHit hit; var collider = core.GetComponent<BoxCollider>(); Vector3 center = collider.bounds.center;
                check(collider.Raycast(new Ray(center + Vector3.forward*6f,Vector3.back), out hit, 10f) && HitscanWeapon.ApplyDamage(hit,200f) && mission.ObjectiveComplete, "Existing hitscan can destroy unlocked real core");
            }
            foreach (int first in new[] {0,1})
            {
                mission.ResetOperationCampaign(25,null); begin(25,1); mission.OperationTargets[first].TakeDamage(10000f); check(mission.ObjectiveComplete,"Final facility choice resolves: " + first);
                begin(25,2); var dragon = spawn(BeachEncounterRole.None,true).GetComponent<BeachBossController>(); dragon.Health.TakeDamage(10000f);
                check(!dragon.Health.IsDead,"Actual dragon invulnerable before two anchors");
                check(!mission.OperationTargets[1].ReceiveBeam(1) && mission.OperationTargets[0].ReceiveBeam(1) && !mission.OperationTargets[1].ReceiveBeam(1),"Anchors enforce order and one attack cannot advance twice");
                var checkpoint = new BeachChapterCheckpoint {chapter=25,wave=2}; mission.CaptureProgress(checkpoint); var profile = new BeachProfile(); profile.PutCheckpoint(checkpoint); BeachProfile decoded; bool future;
                check(BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile),out decoded,out future),"New operation survives real profile checksum/JSON round trip");
                begin(25,2); mission.RestoreProgress(decoded.FindCheckpoint(25)); check(!mission.OperationTargets[0].gameObject.activeSelf && mission.OperationTargets[1].gameObject.activeSelf && mission.Operation.WindowRemaining==0f,"Partial anchor checkpoint restores next node with cancelled transient attack");
                check(mission.OperationTargets[1].ReceiveBeam(2) && mission.ObjectiveComplete,"Second independent beam opens both anchors");
                begin(25,3); dragon=spawn(BeachEncounterRole.None,true).GetComponent<BeachBossController>(); dragon.Health.TakeDamage(30f); float before=dragon.Health.CurrentHealth;
                check(before==dragon.Health.MaxHealth && !mission.TryInteract(),"Final boss shield and signal both closed before window/death");
                mission.OperationTargets[0].ReceiveBeam(3); check(mission.Operation.WindowRemaining==(first==0?11f:7f),"Supply choice changes actual damage-window duration");
                mission.SetOperationActive(false); dragon.Health.TakeDamage(30f); check(dragon.Health.CurrentHealth==before && !mission.HazardTelegraphing,"Pause cancels dangerous beam and closes damage gate");
                mission.SetOperationActive(true); dragon.Health.TakeDamage(30f); check(dragon.Health.CurrentHealth==before-30f,"Actual health damage succeeds inside opened window");
                dragon.TickEncounter(999f,.1f); check(!dragon.Telegraphing,"Dragon native barrage suppressed while mission owns single beam");
                checkpoint=new BeachChapterCheckpoint {chapter=25,wave=3}; mission.CaptureProgress(checkpoint); float savedHealth=checkpoint.operationBossHealth;
                begin(25,3); mission.RestoreProgress(checkpoint); dragon=spawn(BeachEncounterRole.None,true).GetComponent<BeachBossController>();
                check(dragon.Health.CurrentHealth==savedHealth && mission.Operation.WindowRemaining==0f,"Reload preserves dragon HP but requires a fresh beam window");
                mission.OperationTargets[0].ReceiveBeam(4); dragon.Health.TakeDamage(10000f); check(mission.Operation.BossDown && !mission.ObjectiveComplete,"Boss death unlocks signal and cannot itself win");
                checkpoint=new BeachChapterCheckpoint {chapter=25,wave=3}; mission.CaptureProgress(checkpoint); begin(25,3); mission.RestoreProgress(checkpoint); mission.ApplyOperationEncounterState();
                check(director.PendingCount==0 || Get<bool>(director,"pendingBoss")==false,"Boss-dead reload suppresses another boss arrival");
                avatar.transform.position=Get<Transform>(mission,"operationSignal").position; check(mission.TryInteract() && mission.ObjectiveComplete && !mission.TryInteract(),"Manual final evacuation completes only once");
            }
            mission.End(); check(Get<Delegate>(director,"MissionEnemySpawned")==null && !mission.HazardTelegraphing,"Mission exit removes subscriptions and pending attacks");
            foreach(var fixture in fixtures) { var mark=fixture.GetComponent<BeachOperationEnemy>(); if(mark!=null)check(mark.Resolved,"Exited mission roles detached"); }
            check(!EditorApplication.isPlaying,"No Play Mode entered");
            Directory.CreateDirectory("Docs/Testing"); File.WriteAllLines("Docs/Testing/ChapterOperations-EditMode-20261007.txt",log);
            return log.Count+" operation behavior/navigation checks passed in Edit Mode; device feel and FPS not measured.";
        }
        finally
        {
            var mission=host.GetComponent<BeachChapterMission>();if(mission!=null)mission.End();
            foreach(var fixture in fixtures)if(fixture!=null)UnityEngine.Object.DestroyImmediate(fixture);
            UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(avatar);UnityEngine.Object.DestroyImmediate(directorRoot);
            SceneManager.SetActiveScene(saved);if(opened)EditorSceneManager.CloseScene(battle,true);
        }
    }
}
