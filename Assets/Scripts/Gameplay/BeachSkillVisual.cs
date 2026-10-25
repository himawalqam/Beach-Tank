using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Skill-owned visuals: no gameplay scripts or colliders are copied into character projections.
/// </summary>
public sealed class BeachSkillVisual : MonoBehaviour
{
    private readonly List<Object> owned = new List<Object>();
    private readonly List<Material> tinted = new List<Material>();
    private readonly List<Color> tints = new List<Color>();
    private readonly List<Transform> rotating = new List<Transform>();
    private readonly List<Quaternion> restRotations = new List<Quaternion>();
    private readonly List<Vector3> rising = new List<Vector3>();
    private readonly List<Transform> motes = new List<Transform>();
    private readonly List<Vector3> moteSizes = new List<Vector3>();
    private Health target;
    private float born;
    private float until;
    private bool shield;
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly Vector3[] CrystalCorners = {
        Vector3.up * 0.65f, new Vector3(0.5f, -0.12f, 0f), new Vector3(0f, -0.12f, 0.5f),
        new Vector3(-0.5f, -0.12f, 0f), new Vector3(0f, -0.12f, -0.5f), Vector3.down * 0.5f
    };
    private static readonly int[] CrystalFaces = {
        0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4,
        5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1
    };

    public bool Expanding { get; set; }

    private Material material;

    public static BeachSkillVisual Create(string title, Transform parent, Vector3 point, Color tint, float seconds)
    {
        var go = new GameObject(title);
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        go.transform.position = point;
        var fx = go.AddComponent<BeachSkillVisual>();
        fx.born = Time.time;
        fx.until = fx.born + seconds;
        fx.material = fx.NewMaterial(tint);
        return fx;
    }

    private Material NewMaterial(Color tint)
    {
        var template = Resources.Load<Material>("BeachAdventure/SkillHologram");
        var value = new Material(template);
        value.SetColor(TintId, tint);
        owned.Add(value);
        tinted.Add(value);
        tints.Add(tint);
        return value;
    }

    public void Follow(Health value, bool followsShield = false)
    {
        target = value;
        shield = followsShield;
    }

    public void Ring(string title, float radius, float y, Color tint, bool vertical = false, bool spin = false)
    {
        var go = new GameObject(title);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * y;
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = false;
        line.positionCount = 49;
        line.sharedMaterial = NewMaterial(tint);
        line.widthMultiplier = spin ? 0.075f : 0.055f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        if (spin)
        {
            // An unbroken horizontal circle is visually stationary when rotated.
            line.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.025f, 1f), new Keyframe(0.2f, 0.65f), new Keyframe(0.24f, 0f),
                new Keyframe(0.333f, 0f), new Keyframe(0.358f, 1f), new Keyframe(0.533f, 0.65f), new Keyframe(0.573f, 0f),
                new Keyframe(0.666f, 0f), new Keyframe(0.691f, 1f), new Keyframe(0.866f, 0.65f), new Keyframe(0.906f, 0f),
                new Keyframe(1f, 0f)
            );
        }

        for (int i = 0; i <= 48; i++)
        {
            float a = i * Mathf.PI * 2 / 48;
            line.SetPosition(
                i,
                vertical ? new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0) : new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius)
            );
        }

        if (spin)
        {
            rotating.Add(go.transform);
        }
    }

    public void GroundField(BeachSkillGround ground, Transform owner, float radius)
    {
        GroundRing("Cold boundary", radius, ground, owner, new Color(0.3f, 0.8f, 1f, 0.85f));
        GroundRing("Cold inner flow", radius * 0.63f, ground, owner, new Color(0.6f, 0.95f, 1f, 0.65f));
        const int side = 17;
        var vertices = new Vector3[side * side];
        var coordinates = new Vector2[vertices.Length];
        var valid = new bool[vertices.Length];
        var triangles = new List<int>();
        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                int i = z * side + x;
                coordinates[i] = new Vector2(x / (float)(side - 1), z / (float)(side - 1));
                Vector3 offset = new Vector3((x / (float)(side - 1) * 2f - 1f) * radius, 0, (z / (float)(side - 1) * 2f - 1f) * radius);
                Vector3 point;
                point = Vector3.zero;
                valid[i] = offset.sqrMagnitude <= radius * radius && ground.TrySurface(owner, transform.position, transform.position + offset, out point);
                if (valid[i])
                {
                    vertices[i] = transform.InverseTransformPoint(point + Vector3.up * 0.08f);
                }
            }
        }

        for (int z = 0; z < side - 1; z++)
        {
            for (int x = 0; x < side - 1; x++)
            {
                int a = z * side + x;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;
                if (valid[a] && valid[c] && valid[b])
                {
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(b);
                }

                if (valid[b] && valid[c] && valid[d])
                {
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(d);
                }
            }
        }

        var mesh = new Mesh {
            name = "Sampled cold ground"
        };
        mesh.vertices = vertices;
        mesh.uv = coordinates;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        owned.Add(mesh);
        var surface = new GameObject("Cold ground", typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(transform, false);
        surface.GetComponent<MeshFilter>().sharedMesh = mesh;
        var surfaceRenderer = surface.GetComponent<MeshRenderer>();
        var groundMaterial = NewMaterial(new Color(0.25f, 0.75f, 1f, 0.13f));
        groundMaterial.SetFloat("_GroundField", 1f);
        surfaceRenderer.sharedMaterial = groundMaterial;
        surfaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        surfaceRenderer.receiveShadows = false;
        var shards = new List<Vector3>(12 * 48);
        var shardTriangles = new List<int>(12 * 48);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6;
            Vector3 point;
            Vector3 desired = transform.position + new Vector3(Mathf.Cos(angle) * radius * 0.9f, 0, Mathf.Sin(angle) * radius * 0.9f);
            if (!ground.TrySurface(owner, transform.position, desired, out point)) continue;
            Vector3 local = transform.InverseTransformPoint(point);
            AddCrystal(shards, shardTriangles, local + Vector3.up * 0.4f, Quaternion.Euler(0f, i * 30f, 17f), new Vector3(0.32f, 0.9f, 0.32f));
            AddCrystal(shards, shardTriangles, local + Vector3.up * 0.18f + new Vector3(0.12f, 0f, 0.08f), Quaternion.Euler(25f, i * 30f, -25f), new Vector3(0.23f, 0.55f, 0.23f));
            Mote("Cold mist", PrimitiveType.Sphere, transform.InverseTransformPoint(point) + Vector3.up * 0.15f, Vector3.one * 0.12f);
        }

        var crystals = new Mesh {
            name = "Faceted frost crystal clusters"
        };
        crystals.SetVertices(shards);
        crystals.SetTriangles(shardTriangles, 0);
        crystals.RecalculateNormals();
        crystals.RecalculateBounds();
        owned.Add(crystals);
        var cluster = new GameObject("Frost crystal clusters", typeof(MeshFilter), typeof(MeshRenderer));
        cluster.transform.SetParent(transform, false);
        cluster.GetComponent<MeshFilter>().sharedMesh = crystals;
        var crystalRenderer = cluster.GetComponent<MeshRenderer>();
        crystalRenderer.sharedMaterial = NewMaterial(new Color(0.5f, 0.9f, 1f, 0.7f));
        crystalRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        crystalRenderer.receiveShadows = false;
    }

    private static void AddCrystal(List<Vector3> vertices, List<int> triangles, Vector3 position, Quaternion rotation, Vector3 size)
    {
        foreach (int corner in CrystalFaces)
        {
            // Duplicated triangle vertices keep the small crystal facets crisp.
            triangles.Add(vertices.Count);
            vertices.Add(position + rotation * Vector3.Scale(CrystalCorners[corner], size));
        }
    }

    private void GroundRing(string title, float radius, BeachSkillGround ground, Transform owner, Color tint)
    {
        // Separate valid arcs; never connect across walls, water or missing bridge decks.
        LineRenderer line = null;
        int count = 0;
        for (int i = 0; i <= 72; i++)
        {
            float angle = i * Mathf.PI * 2 / 72;
            Vector3 point;
            if (!ground.TrySurface(
                owner,
                transform.position,
                transform.position + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius),
                out point
            ))
            {
                line = null;
                count = 0;
                continue;
            }

            if (line == null)
            {
                var go = new GameObject(title);
                go.transform.SetParent(transform, false);
                line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.sharedMaterial = NewMaterial(tint);
                line.widthMultiplier = 0.09f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
            }

            line.positionCount = ++count;
            line.SetPosition(count - 1, transform.InverseTransformPoint(point + Vector3.up * 0.09f));
        }
    }

    public GameObject Shape(string title, PrimitiveType shape, Vector3 point, Vector3 size, bool spin = false)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = title;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = point;
        go.transform.localScale = size;
        var collider = go.GetComponent<Collider>();
        collider.enabled = false;
        if (Application.isPlaying)
        {
            Destroy(collider);
        }
        else
        {
            DestroyImmediate(collider);
        }

        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        if (shape == PrimitiveType.Sphere && size.sqrMagnitude > 12f)
        {
            var shell = NewMaterial(material.GetColor(TintId));
            shell.SetFloat("_Shell", 1f);
            renderer.sharedMaterial = shell;
        }

        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (spin)
        {
            rotating.Add(go.transform);
        }

        return go;
    }

    public void Mote(string title, PrimitiveType shape, Vector3 point, Vector3 size)
    {
        var go = Shape(title, shape, point, size);
        motes.Add(go.transform);
        rising.Add(point);
        moteSizes.Add(size);
    }

    public void Projection(Transform source)
    {
        var cache = new Dictionary<Material, Material>();
        foreach (var renderer in source.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer is LineRenderer || renderer is ParticleSystemRenderer || renderer.GetComponentInParent<BeachSkillVisual>() != null)
            {
                continue;
            }

            Mesh mesh;
            var skin = renderer as SkinnedMeshRenderer;
            if (skin != null)
            {
                mesh = new Mesh();
                skin.BakeMesh(mesh, false);
                owned.Add(mesh);
            }
            else
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                mesh = filter.sharedMesh;
            }

            var copy = new GameObject(renderer.name + " Projection", typeof(MeshFilter), typeof(MeshRenderer));
            copy.transform.SetParent(transform, false);
            copy.transform.localPosition = source.InverseTransformPoint(renderer.transform.position);
            copy.transform.localRotation = Quaternion.Inverse(source.rotation) * renderer.transform.rotation;
            Vector3 scale = renderer.transform.lossyScale;
            Vector3 rootScale = source.lossyScale;
            copy.transform.localScale = new Vector3(scale.x / rootScale.x, scale.y / rootScale.y, scale.z / rootScale.z);
            copy.GetComponent<MeshFilter>().sharedMesh = mesh;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var original = materials[i];
                Material hologram;
                if (original == null)
                {
                    materials[i] = material;
                    continue;
                }

                if (!cache.TryGetValue(original, out hologram))
                {
                    hologram = NewMaterial(new Color(0.15f, 0.85f, 1f, 0.42f));
                    hologram.SetFloat("_TextureStrength", 0.8f);
                    hologram.SetFloat("_Scan", 1f);
                    string map = original.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                    if (original.HasProperty(map))
                    {
                        hologram.SetTexture("_BaseMap", original.GetTexture(map));
                        hologram.SetTextureScale("_BaseMap", original.GetTextureScale(map));
                        hologram.SetTextureOffset("_BaseMap", original.GetTextureOffset(map));
                    }

                    cache.Add(original, hologram);
                }

                materials[i] = hologram;
            }

            var visual = copy.GetComponent<MeshRenderer>();
            visual.sharedMaterials = materials;
            visual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            visual.receiveShadows = false;
        }

        transform.rotation = source.rotation;
    }

    public bool Advance(float now)
    {
        if (now >= until || target != null && (target.IsDead || shield && target.Shield <= 0f))
        {
            gameObject.SetActive(false);
            return false;
        }

        float age = now - born;
        while (restRotations.Count < rotating.Count)
        {
            restRotations.Add(rotating[restRotations.Count].localRotation);
        }

        for (int i = 0; i < rotating.Count; i++)
        {
            var t = rotating[i];
            if (t != null)
            {
                t.localRotation = Quaternion.Euler(0f, age * (i % 2 == 0 ? 55f : -42f), 0f) * restRotations[i];
            }
        }

        for (int i = 0; i < motes.Count; i++)
        {
            if (motes[i] != null)
            {
                float phase = Mathf.Repeat(age * 0.42f + rising[i].x * 0.2f, 1f);
                motes[i].localPosition = rising[i] + Vector3.up * phase * 1.7f;
                motes[i].localScale = moteSizes[i] * Mathf.Clamp01(Mathf.Sin(phase * Mathf.PI) * 1.4f);
            }
        }

        if (Expanding)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(0.1f, 1f, Mathf.Clamp01(age / (until - born)));
        }

        float duration = Mathf.Max(0.01f, until - born);
        float envelope = Mathf.Clamp01((until - now) / Mathf.Min(0.3f, duration * 0.25f));
        float shimmer = 0.94f + 0.06f * Mathf.Sin(age * 5f);
        for (int i = 0; i < tinted.Count; i++)
        {
            var tint = tints[i];
            tint.a *= envelope * shimmer;
            tinted[i].SetColor(TintId, tint);
        }

        return true;
    }

    private void OnDestroy()
    {
        foreach (var value in owned)
        {
            if (value != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(value);
                }
                else
                {
                    DestroyImmediate(value);
                }
            }
        }

        owned.Clear();
    }
}
