using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A disposable range above the campaign. Trial gear never enters the wallet.
/// </summary>
public sealed class BeachShopPractice : MonoBehaviour
{
    private GameObject arena;
    private readonly List<Material> materials = new List<Material>();
    private readonly List<Health> targets = new List<Health>();

    public Vector3 Spawn { get; private set; }
    public int HitCount { get; private set; }

    public void Build(Vector3 campaignOrigin)
    {
        Clear();
        HitCount = 0;
        arena = new GameObject("工坊试用场");
        arena.transform.position = campaignOrigin + Vector3.up * 1000f;
        Spawn = arena.transform.position + new Vector3(0, 0.15f, -8);
        var floor = Make("试射平台", PrimitiveType.Cube, new Vector3(0, -0.5f, 0), new Vector3(32, 1, 32), new Color(0.12f, 0.23f, 0.3f));
        Make("后护栏", PrimitiveType.Cube, new Vector3(0, 2, 16), new Vector3(32, 4, 1), Color.gray);
        Make("左护栏", PrimitiveType.Cube, new Vector3(-16, 2, 0), new Vector3(1, 4, 32), Color.gray);
        Make("右护栏", PrimitiveType.Cube, new Vector3(16, 2, 0), new Vector3(1, 4, 32), Color.gray);
        Make("前护栏", PrimitiveType.Cube, new Vector3(0, 2, -16), new Vector3(32, 4, 1), Color.gray);
        var wall = Make("折浪金属板", PrimitiveType.Cube, new Vector3(-5, 1.5f, 2), new Vector3(0.3f, 3, 8), new Color(0.3f, 0.6f, 0.7f));
        wall.AddComponent<BeachReflectiveSurface>();
        for (int i = 0; i < 3; i++)
        {
            float height = 0.6f + i * 0.3f;
            Make(
                "跳台 " + (i + 1),
                PrimitiveType.Cube,
                new Vector3(5 + i * 2, height * 0.5f, -1),
                new Vector3(1.5f, height, 2),
                new Color(0.2f, 0.75f, 0.7f)
            );
            var target = Make(
                "试射靶 " + (i + 1),
                PrimitiveType.Capsule,
                new Vector3(-2 + i * 4, 1, 7),
                new Vector3(0.9f, 1, 0.9f),
                new Color(1f, 0.63f, 0.28f)
            );
            target.SetActive(false);
            var hp = target.AddComponent<Health>();
            hp.SetEncounterMaxHealth(10000);
            target.AddComponent<NavMeshAgent>().enabled = false;
            var anim = target.AddComponent<Animator>();
            anim.enabled = false;
            var enemy = target.AddComponent<EnemyAI>();
            enemy.TrainingDummy = true;
            target.AddComponent<BeachEnemyStatus>();
            target.SetActive(true);
            hp.OnTakeDamageEvent += OnHit;
            targets.Add(hp);
        }
    }

    private void OnHit(float damage) => HitCount++;

    private void Update()
    {
        foreach (var hp in targets)
        {
            if (hp != null && hp.CurrentHealth < 5000f)
            {
                hp.ResetHealth();
            }
        }
    }

    private GameObject Make(string title, PrimitiveType shape, Vector3 position, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = title;
        go.transform.SetParent(arena.transform, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        var material = new Material(shader);
        material.color = color;
        materials.Add(material);
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    public void Clear()
    {
        foreach (var hp in targets)
        {
            if (hp != null)
            {
                hp.OnTakeDamageEvent -= OnHit;
            }
        }

        targets.Clear();
        if (arena != null)
        {
            arena.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(arena);
            }
            else
            {
                DestroyImmediate(arena);
            }
        }

        arena = null;
        foreach (var material in materials)
        {
            if (Application.isPlaying)
            {
                Destroy(material);
            }
            else
            {
                DestroyImmediate(material);
            }
        }

        materials.Clear();
    }

    private void OnDisable() => Clear();
}
