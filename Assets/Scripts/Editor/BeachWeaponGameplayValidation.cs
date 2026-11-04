using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BeachWeaponGameplayValidation
{
    [MenuItem("Tools/Beach Game/Validate Weapon Gameplay")]
    private static void Menu() => Debug.Log(Run());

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
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        string result;
        try
        {
            SceneManager.SetActiveScene(scene);
            var a = Box("First enemy", 5, true);
            var b = Box("Second enemy", 8, true);
            var wall = Box("Wall", 10, false);
            var c = Box("Behind wall", 12, true);
            Physics.SyncTransforms();
            var trace = new BeachWeaponBallistics();
            Vector3 end;
            Vector3 normal;
            bool surface;
            int count = 0;
            Action<RaycastHit> hit = h =>
            {
                HitscanWeapon.ApplyDamage(h, 20);
                count++;
            };
            trace.Cast(new Ray(Vector3.zero, Vector3.forward), 20, 0, 1 << 29, null, hit, out end, out normal, out surface);
            check(count == 1 && a.CurrentHealth == 80 && b.CurrentHealth == 100, "AR hits only first enemy");
            count = 0;
            trace.Cast(new Ray(Vector3.zero, Vector3.forward), 20, 1, 1 << 29, null, hit, out end, out normal, out surface);
            check(count == 2 && a.CurrentHealth == 60 && b.CurrentHealth == 80, "Shared ballistic query honors one extra penetration");
            count = 0;
            trace.Cast(new Ray(Vector3.zero, Vector3.forward), 20, 6, 1 << 29, null, hit, out end, out normal, out surface);
            check(count == 3 && c.CurrentHealth == 100 && end.z < 10, "Even maximum penetration stops at a wall");
            check(BeachWeaponBallistics.PelletDirection(Vector3.forward, 0, 1, 0f, 0f) == Vector3.forward,
                "Zero spread shared direction stays forward");
            check(
                BeachWeaponCatalog.Get(1).MoveAccuracy < BeachWeaponCatalog.Get(0).MoveAccuracy && BeachWeaponCatalog.Get(1).Range < BeachWeaponCatalog.Get(0).Range,
                "Pulse weapon retains mobile short-range handling"
            );
            check(
                BeachWeaponCatalog.Get(3).Trait == BeachWeaponTrait.Charged && BeachWeaponCatalog.Get(3).FireInterval > BeachWeaponCatalog.Get(0).FireInterval,
                "Charged weapon declares its charge-driven ballistic contract"
            );
            check(
                BeachWeaponCatalog.Get(2).Trait == BeachWeaponTrait.Sticky && BeachWeaponCatalog.Get(2).PelletCount == 1,
                "Sticky weapon declares one projectile rather than shotgun pellets"
            );
            result = checks + " shared weapon ballistics checks passed.";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }
        return result + "\n" + BeachExoticWeaponValidation.Run();
    }

    private static Health Box(string name, float z, bool damageable)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = 29;
        go.transform.position = new Vector3(0, 0, z);
        if (!damageable) return null;
        var hp = go.AddComponent<Health>();
        go.AddComponent<EnemyAI>();
        hp.ResetHealth();
        return hp;
    }
}
