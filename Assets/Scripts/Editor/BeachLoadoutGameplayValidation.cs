using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class BeachLoadoutGameplayValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Hidden).GetValue(o);

    private static void Set(object o, string name, object value) => o.GetType().GetField(name, Hidden).SetValue(o, value);

    private static void Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Hidden).Invoke(o, args);

    private static readonly List<EnemyAI> fixtures = new List<EnemyAI>();

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        float scale = Time.timeScale;
        float fixedStep = Time.fixedDeltaTime;
        var cursor = Cursor.lockState;
        bool visible = Cursor.visible;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        var random = UnityEngine.Random.state;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var pool = poolField.GetValue(null);
        var practiceField = typeof(BeachSceneFlow).GetField("<Practice>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var previousPractice = practiceField.GetValue(null);
        var log = new List<string>();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            log.Add("PASS " + text);
        };
        BeachTouchHitArea.SuspendEditorRefresh = true;
        using (new BeachValidationStorageScope())
        {
            var memory = new BeachEconomyValidation.Memory();
            memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 1000, crystals: 10, characters: 4095));
            memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { selectedCharacter = BeachCharacterCatalog.DefaultId, tutorialCompleted = true });
            BeachPlatformStorage.EditorValidationStorage = memory;
            var gear = new BeachLoadoutState(1023, 15, 6, 8);
            practiceField.SetValue(null, new BeachShopTrialSpec(0, gear));
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            BeachRunController owner = null;
            try
            {
                owner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
                poolField.SetValue(
                    null,
                    scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ObjectPoolManager>(true)).Single()
                );
                Call(owner, "Awake");
                var player = Get<PlayerController>(owner, "player");
                var combat = player.GetComponent<PlayerCombat>();
                var hp = player.GetComponent<Health>();
                var input = player.GetComponent<PlayerInputRouter>();
                player.GetComponent<Animator>().Rebind();
                player.GetComponent<Animator>().Update(0);
                Call(hp, "Awake");
                Call(player.GetComponent<PlayerAnimation>(), "Awake");
                Call(player, "Awake");
                Call(combat, "Awake");
                Call(player, "Start");
                Call(owner, "OnEnable");
                var view = Get<BeachRunUI>(owner, "view");
                view.Bind(owner);
                Set(owner, "selectedChapter", 1);
                Set(owner, "useStandaloneHub", false);
                owner.StartRun();
                var equipment = owner.GetComponent<BeachAdventure>().Equipment;
                var range = owner.GetComponent<BeachShopPractice>();
                check(
                    owner.Run.IsShopTrial && owner.Run.Phase == BeachRunPhase.Combat && range != null,
                    "Actual controller starts the disposable shop range"
                );
                check(
                    player.transform.position.y > 900 && Vector3.Distance(player.transform.position, range.Spawn) < 0.01f,
                    "Trial avatar spawns on its isolated platform"
                );
                check(!Get<EnemyDirector>(owner, "director").EncounterRunning, "Campaign spawning remains disabled in trial");
                check(
                    Mathf.Approximately(player.EffectiveJumpHeight, 1.275f) && equipment.RepairMultiplier == 1.25f,
                    "Actual avatar receives trial shoes and tool"
                );
                var dummies = Get<GameObject>(range, "arena").GetComponentsInChildren<EnemyAI>();
                check(dummies.Length == 3 && dummies.All(e => e.TrainingDummy), "Three non-attacking reusable training targets");
                foreach (var e in dummies)
                {
                    Call(e.GetComponent<Health>(), "Awake");
                    Call(e, "Awake");
                    Call(e, "OnEnable");
                    fixtures.Add(e);
                    e.ConfigureTarget(player.transform, null);
                    Call(e, "Update");
                }

                int hits = range.HitCount;
                dummies[0].GetComponent<Health>().TakeDamage(22);
                check(
                    range.HitCount == hits + 1 && !dummies[0].GetComponent<Health>().IsDead,
                    "Trial target registers actual weapon damage without campaign reward"
                );
                Set(combat, "hitMask", (LayerMask)(1 << 29));
                Set(combat, "shotFeedback", null);
                Set(combat, "soundscape", null);
                Set(combat, "cameraFollow", null);
                Vector3 origin = range.Spawn + new Vector3(0, 1, 0);
                var target = Enemy("Ricochet target", origin + new Vector3(-3, 0, 4));
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Controlled reflector";
                wall.layer = 29;
                wall.transform.position = origin + Vector3.forward * 4;
                wall.transform.rotation = Quaternion.Euler(0, 45, 0);
                wall.transform.localScale = new Vector3(6, 4, 0.1f);
                wall.AddComponent<BeachReflectiveSurface>();
                Physics.SyncTransforms();
                combat.ConfigureAdventure(0, 1);
                combat.ApplyRunStats(owner.Run, 0);
                combat.FirePattern(origin, Vector3.forward, true, false);
                check(
                    Mathf.Abs(target.CurrentHealth - (100 - BeachWeaponCatalog.Get(0).Damage * 1.25f * 0.9f * 0.65f)) < 0.02f && (equipment.TrainingMask & 1) != 0,
                    "Actual ray reflects once and retains the existing aim bonus with 90% x 65% module damage; hp=" + target.CurrentHealth + " training=" + equipment.TrainingMask
                );
                UnityEngine.Object.DestroyImmediate(wall.GetComponent<BeachReflectiveSurface>());
                target.ResetHealth();
                combat.FirePattern(origin, Vector3.forward, true, false);
                check(target.CurrentHealth == 100, "Ordinary unmarked surfaces do not reflect");
                wall.SetActive(false);
                combat.ConfigureAdventure(1, 1);
                combat.ApplyRunStats(owner.Run, 0);
                check(Get<int>(combat, "maxAmmo") == 18, "Dash pulse module reduces the new 24-round magazine by six");
                equipment.Dash();
                check(
                    !equipment.TryFan(0) && equipment.TryFan(1) && !equipment.TryFan(1),
                    "One-round requirement, one boosted pulse per dash, cooldown"
                );
                equipment.BeginChapter();
                combat.RestoreAmmo(10, 30);
                equipment.Dash();
                input.SetFire(true);
                input.Sample();
                var shots = (IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", Hidden).Invoke(combat, new object[] { 1, 0.075f });
                shots.MoveNext();
                input.SetFire(false);
                check(combat.CurrentAmmo == 9, "Real firing routine spends one existing round for the boosted pulse");
                combat.ConfigureAdventure(2, 1);
                combat.ApplyRunStats(owner.Run, 0);
                check(
                    Get<FireMode>(combat, "currentFireMode") == FireMode.Single && Mathf.Approximately(Get<float>(combat, "runFireRate"), BeachWeaponCatalog.Get(2).FireInterval * 1.15f),
                    "Aerial sticky module uses single-shot mode and slower interval"
                );
                var movement = typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic);
                Set(player, "movementState", Enum.Parse(movement, "Jumping"));
                Set(player, "verticalVelocity", 5f);
                equipment.BeginPattern(new Vector3(0, 0.7f, 1));
                check(
                    Get<Vector3>(player, "chargeImpulse").z < 0 && Get<Vector3>(player, "chargeImpulse").y == 0 && Get<float>(player, "verticalVelocity") == 5f,
                    "Air recoil is horizontal and does not add jump velocity"
                );
                Set(player, "chargeImpulse", Vector3.right);
                equipment.BeginPattern(Vector3.forward);
                check(Get<Vector3>(player, "chargeImpulse") == Vector3.right, "Air recoil only occurs once before landing");
                for (int i = 0; i < 3; i++)
                {
                    equipment.BeginPattern(Vector3.forward);
                    equipment.StickyHit(target, true, true);
                }

                check((equipment.TrainingMask & 2) != 0, "Three airborne sticky-hit callbacks record the training contract");
                Set(player, "movementState", Enum.Parse(movement, "Grounded"));
                Call(equipment, "LateUpdate");
                Set(player, "movementState", Enum.Parse(movement, "Jumping"));
                equipment.BeginPattern(Vector3.forward);
                check(Get<Vector3>(player, "chargeImpulse").z < 0, "Landing resets aerial recoil");
                combat.ConfigureAdventure(3, 1);
                combat.ApplyRunStats(owner.Run, 0);
                Set(combat, "releasedChargePower", 0.4f);
                equipment.DirectHit(target, false);
                check(Get<float>(equipment, "anchorUntil") == 0f, "Short charge does not activate the anchor module");
                Set(combat, "releasedChargePower", 1f);
                equipment.DirectHit(target, false);
                check(
                    Get<float>(equipment, "anchorUntil") > Time.time && Get<float>(equipment, "anchorReady") >= Time.time + 7.9f,
                    "One full-charge hit creates a bounded anchor zone with cooldown"
                );
                target.transform.position = player.transform.position + Vector3.forward;
                Set(equipment, "anchorPoint", target.transform.position);
                Set(equipment, "nextZoneTick", 0f);
                Call(equipment, "LateUpdate");
                check(
                    Mathf.Approximately(target.GetComponent<BeachEnemyStatus>().MovementFactor, 0.65f),
                    "Actual anchor zone slows nearby ordinary enemy by 35 percent"
                );
                var boss = Enemy("Control immune boss", target.transform.position + Vector3.right * 0.2f);
                boss.gameObject.AddComponent<BeachBossController>();
                Set(equipment, "nextZoneTick", 0f);
                Call(equipment, "LateUpdate");
                check(
                    boss.GetComponent<BeachEnemyStatus>().MovementFactor == 1 && !boss.GetComponent<BeachEnemyStatus>().ElectricHit(),
                    "Boss ignores new anchor slow and electric control"
                );
                combat.ConfigureAdventure(4, 1);
                combat.ApplyRunStats(owner.Run, 2);
                check(
                    Get<int>(combat, "maxAmmo") == 16 && Mathf.Approximately(Get<float>(combat, "reloadTime"), 2.4f * 0.85f),
                    "Electric mastery grants magazine and reload improvements"
                );
                target.transform.position = origin + Vector3.forward * 5;
                var second = Enemy("Second electric target", origin + new Vector3(3, 0, 5));
                Physics.SyncTransforms();
                combat.FirePattern(origin, Vector3.forward, true, false);
                combat.FirePattern(origin, Vector3.forward, true, false);
                check(target.GetComponent<BeachEnemyStatus>().ElectricCharges == 2, "Actual electric gun stacks charges on direct hit");
                combat.FirePattern(origin, (second.transform.position - origin).normalized, true, false);
                check(
                    target.GetComponent<BeachEnemyStatus>().ElectricCharges == 0 && second.GetComponent<BeachEnemyStatus>().ElectricCharges == 0,
                    "Direct and conducted hits each contribute to the target's independent three-hit discharge"
                );
                int training = equipment.TrainingMask;
                var slot = (BeachShopTrialSpec)practiceField.GetValue(null);
                slot.Loadout.Equip(9);
                equipment.BeginChapter();
                var mission = owner.GetComponent<BeachChapterMission>();
                Set(mission, "missionType", BeachMissionType.Secure);
                Set(mission, "<ObjectiveComplete>k__BackingField", false);
                Set(mission, "<ObjectivePosition>k__BackingField", player.transform.position);
                var foe = target.GetComponent<EnemyAI>();
                target.transform.position = player.transform.position + Vector3.forward * 2;
                foe.ConfigureTarget(player.transform, null);
                boss.transform.position = player.transform.position + Vector3.right;
                boss.GetComponent<EnemyAI>().ConfigureTarget(player.transform, null);
                Call(equipment, "TickFloat", 1f);
                check(Get<BeachSkillVisual>(equipment, "floatEffect") == null, "Float waits for two seconds beside objective under threat");
                Call(equipment, "TickFloat", 1.1f);
                check(
                    Get<BeachSkillVisual>(equipment, "floatEffect") != null && Get<int>(equipment, "floatUses") == 1 && foe.IsDecoyed && !boss.GetComponent<EnemyAI>().IsDecoyed,
                    "Actual float visual attracts ordinary enemies and excludes boss"
                );
                equipment.ClearWorld();
                check(!foe.IsDecoyed && foe.CombatTarget == player.transform, "Float cleanup restores the original combat target");
                Call(equipment, "TickFloat", 3f);
                check(Get<int>(equipment, "floatUses") == 1, "Float cooldown survives phase/world cleanup");
                Set(equipment, "floatReady", Time.time - 1);
                Call(equipment, "TickFloat", 2.1f);
                check(Get<int>(equipment, "floatUses") == 2, "Second float available after cooldown");
                Set(equipment, "floatUntil", Time.time - 1);
                Call(equipment, "TickFloat", 0f);
                Set(equipment, "floatReady", Time.time - 1);
                Call(equipment, "TickFloat", 3f);
                check(
                    Get<BeachSkillVisual>(equipment, "floatEffect") == null && Get<int>(equipment, "floatUses") == 2,
                    "Expiry cleans the float and per-chapter limit prevents a third use"
                );
                slot.Loadout.Equip(7);
                slot.Loadout.Equip(4);
                equipment.BeginChapter();
                check(
                    combat.PickupRadius == 4.5f && Mathf.Approximately(player.EffectiveJumpHeight, 1.65f),
                    "Actual magnetic tool extends existing pickup range; spring shoe uses original 110 percent"
                );
                slot.Loadout.Equip(8);
                equipment.BeginChapter();
                var boat = new GameObject("Repair behavior fixture");
                boat.transform.position = player.transform.position;
                var hull = boat.AddComponent<Health>();
                hull.SetEncounterMaxHealth(300);
                hull.TakeDamage(100);
                var escort = boat.AddComponent<BeachEscortMission>();
                Set(escort, "health", hull);
                Set(escort, "player", player.transform);
                Set(escort, "equipment", equipment);
                Set(escort, "repairs", 1);
                Set(escort, "clock", 3f);
                owner.Run.Begin(1);
                int coins = owner.Progress.Coins;
                check(
                    owner.TryRepairBoat(escort) && hull.CurrentHealth == 275 && owner.Progress.Coins == coins - BeachEconomy.BoatRepairCost,
                    "Real repair transaction charges the configured boat repair cost and heals 75 with toolkit"
                );
                check(!owner.TryRepairBoat(escort) && owner.Progress.Coins == coins - BeachEconomy.BoatRepairCost, "Exhausted repair cannot charge again");
                owner.Run.BeginShopTrial();
                Set(equipment, "<TrainingMask>k__BackingField", training);
                foreach (var e in fixtures)
                {
                    if (e != null)
                    {
                        Call(e, "OnDisable");
                    }
                }

                owner.ReturnToMenu();
                check(
                    owner.Run.Phase == BeachRunPhase.Menu && Get<GameObject>(range, "arena") == null && Get<List<Material>>(range, "materials").Count == 0,
                    "Returning from trial destroys its arena and owned materials"
                );
                check(
                    owner.Progress.Loadout.OwnedMask == 0 && owner.Progress.Loadout.TrainingMask == training && owner.Progress.Loadout.Shoe == -1 && owner.Progress.Loadout.Tool == -1,
                    "Only trial training progress is saved, never trial ownership or equipment"
                );
                return Finish(log);
            }
            finally
            {
                if (owner != null)
                {
                    Call(owner, "OnDisable");
                }

                foreach (var e in fixtures)
                {
                    if (e != null)
                    {
                        Call(e, "OnDisable");
                    }
                }

                fixtures.Clear();
                if (owner != null && owner.GetComponent<BeachShopPractice>() != null)
                {
                    owner.GetComponent<BeachShopPractice>().Clear();
                }

                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(scene, true);
                poolField.SetValue(null, pool);
                practiceField.SetValue(null, previousPractice);
                Time.timeScale = scale;
                Time.fixedDeltaTime = fixedStep;
                Cursor.lockState = cursor;
                Cursor.visible = visible;
                UnityEngine.Random.state = random;
                BeachTouchHitArea.SuspendEditorRefresh = refresh;
            }
        }
    }

    private static string Finish(List<string> log)
    {
        string result = log.Count + " authored range/loadout/combat checks passed in Edit Mode.\n" + string.Join("\n", log);
        File.WriteAllText("Docs/Testing/CoastShop-20261016/Gameplay.txt", result);
        return result;
    }

    private static Health Enemy(string name, Vector3 point)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = 29;
        go.transform.position = point;
        var hp = go.AddComponent<Health>();
        hp.ResetHealth();
        go.AddComponent<NavMeshAgent>().enabled = false;
        go.AddComponent<Animator>().enabled = false;
        var e = go.AddComponent<EnemyAI>();
        e.TrainingDummy = true;
        Call(e, "Awake");
        Call(e, "OnEnable");
        fixtures.Add(e);
        go.AddComponent<BeachEnemyStatus>();
        return hp;
    }
}
