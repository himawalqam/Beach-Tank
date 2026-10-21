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
        try
        {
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
            check(count == 2 && a.CurrentHealth == 60 && b.CurrentHealth == 80, "DMR penetrates one enemy");
            count = 0;
            trace.Cast(new Ray(Vector3.zero, Vector3.forward), 20, 6, 1 << 29, null, hit, out end, out normal, out surface);
            check(count == 3 && c.CurrentHealth == 100 && end.z < 10, "Even maximum penetration stops at a wall");
            Vector3 first = Vector3.zero;
            float widest = 0;
            for (int i = 0; i < 7; i++)
            {
                Vector3 direction = BeachWeaponBallistics.PelletDirection(Vector3.forward, i, 7, 8.5f, 0);
                if (i == 0)
                {
                    first = direction;
                }

                widest = Mathf.Max(widest, Vector3.Angle(Vector3.forward, direction));
                check(Mathf.Abs(direction.magnitude - 1f) < 0.0001f, "Pellet direction normalized");
            }

            check(first == Vector3.forward && widest > 8f, "Real multi-ray shotgun cone");
            check(
                Vector3.Angle(Vector3.forward, BeachWeaponBallistics.PelletDirection(Vector3.forward, 6, 7, 8.5f * 0.3f, 0)) < 3f,
                "Aiming narrows cone"
            );
            check(
                BeachWeaponCatalog.Get(1).MoveAccuracy < BeachWeaponCatalog.Get(0).MoveAccuracy && BeachWeaponCatalog.Get(1).Range < BeachWeaponCatalog.Get(0).Range,
                "SMG supports mobile close range"
            );
            check(
                BeachWeaponCatalog.Get(3).Pierce == 1 && BeachWeaponCatalog.Get(3).FireInterval > BeachWeaponCatalog.Get(0).FireInterval,
                "DMR trades cadence for penetration"
            );
            check(
                BeachWeaponCatalog.Get(2).PelletCount == 7 && BeachWeaponCatalog.Get(2).Range == 16,
                "Shotgun pellets and range contract"
            );
            return checks + " weapon ballistics checks passed; real Unity physics, temporary additive scene.";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }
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
