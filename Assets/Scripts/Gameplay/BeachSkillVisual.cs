using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Skill-owned visuals: no gameplay scripts or colliders are copied into character projections.
/// </summary>
public sealed class BeachSkillVisual : MonoBehaviour
{
    private readonly List<Object> owned = new List<Object>();
    private readonly List<Transform> rotating = new List<Transform>();
    private readonly List<Vector3> rising = new List<Vector3>();
    private readonly List<Transform> motes = new List<Transform>();
    private Health target;
    private float born;
    private float until;
    private float opacity;
    private bool shield;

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
        fx.opacity = tint.a;
        fx.material = fx.NewMaterial(tint);
        return fx;
    }

    private Material NewMaterial(Color tint)
    {
        var template = Resources.Load<Material>("BeachAdventure/SkillHologram");
        var value = new Material(template);
        value.SetColor("_Tint", tint);
        owned.Add(value);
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
        line.loop = true;
        line.positionCount = 48;
        line.sharedMaterial = NewMaterial(tint);
        line.widthMultiplier = 0.09f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < 48; i++)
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
        var valid = new bool[vertices.Length];
        var triangles = new List<int>();
        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                int i = z * side + x;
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
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        owned.Add(mesh);
        var surface = new GameObject("Cold ground", typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(transform, false);
        surface.GetComponent<MeshFilter>().sharedMesh = mesh;
        surface.GetComponent<MeshRenderer>().sharedMaterial = NewMaterial(new Color(0.25f, 0.75f, 1f, 0.16f));
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6;
            Vector3 point;
            Vector3 desired = transform.position + new Vector3(Mathf.Cos(angle) * radius * 0.9f, 0, Mathf.Sin(angle) * radius * 0.9f);
            if (!ground.TrySurface(owner, transform.position, desired, out point)) continue;
            var crystal = Shape(
                "Ice crystal",
                PrimitiveType.Cube,
                transform.InverseTransformPoint(point) + Vector3.up * 0.45f,
                new Vector3(0.18f, 0.9f, 0.18f)
            );
            crystal.transform.localRotation = Quaternion.Euler(0, i * 30, 20);
            Mote("Cold mist", PrimitiveType.Sphere, transform.InverseTransformPoint(point) + Vector3.up * 0.15f, Vector3.one * 0.12f);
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
        foreach (var t in rotating)
        {
            if (t != null)
            {
                t.localRotation = Quaternion.Euler(0, age * 65, 0);
            }
        }

        for (int i = 0; i < motes.Count; i++)
        {
            if (motes[i] != null)
            {
                motes[i].localPosition = rising[i] + Vector3.up * Mathf.Repeat(age * 0.7f + rising[i].x * 0.2f, 1.7f);
            }
        }

        if (Expanding)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(0.1f, 1f, Mathf.Clamp01(age / (until - born)));
        }

        if (material != null)
        {
            var tint = material.GetColor("_Tint");
            tint.a = opacity * (0.82f + 0.18f * Mathf.Sin(age * 5));
            material.SetColor("_Tint", tint);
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
