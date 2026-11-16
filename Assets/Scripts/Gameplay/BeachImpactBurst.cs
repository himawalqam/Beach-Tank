using UnityEngine;
using UnityEngine.Rendering;

public enum BeachImpactLook
{
    Body,
    Surface,
    Armor,
    Pressure,
    Critical,
    Elimination,
    Electric,
    Blast,
    Landing,
    Muzzle,
    GroundShock
}

/// <summary>One mesh per pooled impact. All fragments are visual and use a fixed vertex budget.</summary>
internal sealed class BeachImpactBurst
{
    private const int Capacity = 36;
    private const int Flash = 0;
    private const int Spark = 1;
    private const int Arc = 2;
    private const int Dust = 3;
    private const int Chip = 4;
    private const int Shockwave = 5;
    private const int Flame = 6;
    private static readonly Bounds VisibleBounds = new Bounds(Vector3.zero, Vector3.one * 7f);

    private readonly Transform root;
    private readonly Mesh mesh;
    private readonly Vector3[] vertices = new Vector3[Capacity * 4];
    private readonly Vector2[] coords = new Vector2[Capacity * 4];
    private readonly Vector2[] shapes = new Vector2[Capacity * 4];
    private readonly Color[] colors = new Color[Capacity * 4];
    private readonly int[] triangles = new int[Capacity * 6];
    private BeachImpactLook look;
    private Color tint;
    private int quality;
    private uint seed;
    private int count;

    public BeachImpactBurst(GameObject go, Material material)
    {
        root = go.transform;
        mesh = new Mesh { name = "Pooled combat impact", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        for (int i = 0; i < Capacity; i++)
        {
            int v = i * 4;
            coords[v] = new Vector2(-1, -1);
            coords[v + 1] = new Vector2(-1, 1);
            coords[v + 2] = new Vector2(1, 1);
            coords[v + 3] = new Vector2(1, -1);
            int t = i * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, coords);
        mesh.bounds = VisibleBounds;
    }

    public static float Duration(BeachImpactLook look)
    {
        switch (look)
        {
            case BeachImpactLook.Landing: return 0.52f;
            case BeachImpactLook.Blast: return 0.68f;
            case BeachImpactLook.GroundShock: return 0.55f;
            case BeachImpactLook.Muzzle: return 0.10f;
            case BeachImpactLook.Elimination: return 0.36f;
            case BeachImpactLook.Critical: return 0.32f;
            case BeachImpactLook.Pressure: return 0.28f;
            default: return 0.23f;
        }
    }

    public void Restart(BeachImpactLook style, Color color, int detail, uint burstSeed)
    {
        look = style;
        tint = color;
        quality = detail;
        seed = burstSeed;
    }

    public void Draw(float age, Camera camera)
    {
        count = 0;
        Vector3 right = camera != null ? root.InverseTransformDirection(camera.transform.right) : Vector3.right;
        Vector3 up = camera != null ? root.InverseTransformDirection(camera.transform.up) : Vector3.up;
        Vector3 towardView = Vector3.Cross(right, up).normalized;
        if (look == BeachImpactLook.Muzzle)
        {
            DrawMuzzle(age, right, up, towardView);
            Upload();
            return;
        }

        bool landing = look == BeachImpactLook.Landing;
        bool blast = look == BeachImpactLook.Blast;
        bool groundShock = look == BeachImpactLook.GroundShock;
        bool critical = look == BeachImpactLook.Critical;
        bool kill = look == BeachImpactLook.Elimination;
        bool pressure = look == BeachImpactLook.Pressure;
        bool armor = look == BeachImpactLook.Armor;
        bool surface = look == BeachImpactLook.Surface;
        bool electric = look == BeachImpactLook.Electric;
        float phase = Mathf.Clamp01(age / Duration(look));
        float spread = 1f - (1f - phase) * (1f - phase);
        float fade = 1f - phase;
        Vector3 contact = Vector3.forward * (blast || landing ? 0.025f : 0.07f);
        Vector3 gravity = root.InverseTransformDirection(Vector3.up);

        if (blast || groundShock)
        {
            // Align the expanding front to the horizon even when the hit normal is vertical.
            Vector3 east = Vector3.Cross(gravity, Vector3.forward);
            if (east.sqrMagnitude < 0.001f) east = Vector3.right;
            east.Normalize();
            Vector3 north = Vector3.Cross(east, gravity);
            float radius = Mathf.Lerp(0.12f, groundShock ? 1.55f : 1.12f, spread);
            Vector3 basePoint = gravity * 0.045f;
            Add(basePoint, east * radius, north * radius, tint, fade * 1.7f, Shockwave, Pick(3));
            if (quality > 0)
            {
                float echo = radius * 0.76f;
                Add(basePoint + gravity * 0.025f, east * echo, north * echo, tint, fade * fade * 0.52f, Shockwave, Pick(4));
            }

            float fire = 1f - Mathf.Clamp01(age / (groundShock ? 0.26f : 0.33f));
            float height = (groundShock ? 0.52f : 0.64f) * (1f + spread * 0.5f);
            Add(gravity * (height * 0.62f), right * (groundShock ? 0.25f : 0.46f),
                up * height, tint, fire * fire * 1.85f, Flame, Pick(8));
        }

        if (!landing)
        {
            float pop = Mathf.Clamp01(1f - age / (critical || kill ? 0.14f : 0.08f));
            float radius = blast || groundShock ? 0.46f : critical || kill ? 0.38f : pressure ? 0.26f : 0.17f;
            Add(contact, right * radius, up * radius, tint, pop * 2.2f, Flash, 0f);
            if (critical)
            {
                Vector3 diagonal = (right + up) * 0.7071f;
                Add(contact, diagonal * (0.38f + spread * 0.19f), (up - right) * 0.09f,
                    new Color(1f, 0.91f, 0.55f), pop * 1.45f, Flash, 0f);
            }
        }

        if (critical || kill || pressure || electric)
        {
            float radius = Mathf.Lerp(0.15f, kill ? 0.63f : 0.50f, spread);
            Add(contact, right * radius, up * radius, tint, fade * 1.5f, Arc, Pick(0));
            if (quality >= 1 && (critical || kill || electric))
                Add(contact, right * radius * 0.72f, up * radius * 0.72f, tint, fade * 0.46f, Arc, Pick(1));
        }

        int sparks = landing ? 0 : critical || kill || blast || groundShock ? 9 + quality * 4 : pressure || armor ? 6 + quality * 3 : 3 + quality * 2;
        for (int i = 0; i < sparks; i++)
        {
            int key = 10 + i * 4;
            float angle = (i + Pick(key)) * Mathf.PI * 2f / sparks + Pick(2) * Mathf.PI * 2f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            Vector3 velocity = radial * Mathf.Lerp(0.74f, 1.34f, Pick(key + 1)) + Vector3.forward * Pick(key + 2) * 0.48f;
            float reach = blast || groundShock ? 0.86f : critical || kill ? 0.56f : pressure || armor ? 0.36f : 0.28f;
            Vector3 point = contact + velocity * (0.02f + reach * spread);
            point -= gravity * (age * age * (blast ? 1.1f : 2f));
            Vector3 along = Vector3.ProjectOnPlane(velocity, towardView).normalized;
            if (along.sqrMagnitude < 0.01f) along = up;
            Vector3 cross = Vector3.Cross(along, towardView);
            float length = Mathf.Lerp(0.055f, critical || kill ? 0.20f : 0.135f, Pick(key + 3)) * (0.34f + 0.66f * fade);
            float width = (electric ? 0.018f : 0.026f) * (0.42f + 0.58f * fade);
            Color sparkTint = blast || groundShock ? Color.Lerp(tint, new Color(1f, 0.7f, 0.24f), Pick(key + 1) * 0.62f) : tint;
            Add(point, cross * width, along * length, sparkTint, fade * fade * (armor ? 2.1f : 1.7f), Spark, 0f);
        }

        int dust = landing || blast ? 3 + quality * 2 : kill || surface ? 1 + quality : 0;
        for (int i = 0; i < dust; i++)
        {
            int key = 100 + i * 3;
            float angle = (i + Pick(key)) * Mathf.PI * 2f / dust;
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            float drift = (landing ? 0.55f : blast ? 0.73f : 0.27f) * spread;
            Vector3 point = contact + radial * drift + Vector3.forward * (0.07f + phase * 0.13f);
            float size = (landing || blast ? 0.20f : 0.13f) + phase * Mathf.Lerp(0.10f, 0.23f, Pick(key + 1));
            Color smoke = landing || surface ? Color.Lerp(tint, new Color(0.43f, 0.32f, 0.22f), 0.33f)
                : new Color(0.39f, 0.36f, 0.31f);
            Add(point, right * size * 1.45f, up * size * 0.73f, smoke,
                Mathf.SmoothStep(0.36f, 1f, phase * 4f) * fade * (landing ? 0.61f : 0.46f), Dust, Pick(key + 2));
        }

        int chips = landing || blast || kill ? 3 + quality : surface || armor ? 1 + quality : 0;
        for (int i = 0; i < chips; i++)
        {
            int key = 130 + i * 3;
            float angle = (i + Pick(key)) * Mathf.PI * 2f / chips;
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            float arch = 4f * phase * fade;
            Vector3 point = contact + radial * (0.04f + spread * (landing || blast ? 0.43f : 0.25f)) +
                Vector3.forward * (arch * 0.22f + 0.03f);
            float size = Mathf.Lerp(0.021f, 0.052f, Pick(key + 1));
            float spin = angle + phase * Mathf.Lerp(2f, 5f, Pick(key + 2));
            Vector3 axis = right * Mathf.Cos(spin) + up * Mathf.Sin(spin);
            Vector3 across = Vector3.Cross(towardView, axis);
            Color color = armor ? new Color(0.49f, 0.63f, 0.67f) : Color.Lerp(tint, new Color(0.40f, 0.30f, 0.24f), 0.63f);
            Add(point, axis * size, across * size * 0.82f, color, Mathf.Min(1f, fade * 2f), Chip, 0f);
        }

        Upload();
    }

    private void DrawMuzzle(float age, Vector3 right, Vector3 up, Vector3 towardView)
    {
        float phase = Mathf.Clamp01(age / Duration(look));
        float fade = 1f - phase;
        Vector3 bore = Vector3.forward;
        Vector3 across = Vector3.Cross(bore, towardView);
        if (across.sqrMagnitude < 0.01f) across = right;
        across.Normalize();
        float height = Mathf.Lerp(0.24f, 0.39f, phase);
        Vector3 center = bore * (height * 0.92f);
        Add(center, across * (0.11f * fade + 0.03f), bore * height, tint, fade * fade * 2.4f, Flame, Pick(0));
        Add(bore * 0.10f, right * 0.16f, up * 0.16f, tint, fade * fade * 1.85f, Flash, 0f);
        if (quality == 0) return;

        Vector3 side = Vector3.Cross(bore, across);
        Add(center, side * 0.12f, bore * height, tint, fade * fade * 1.3f, Flame, Pick(1));
    }

    private void Upload()
    {
        // Keep the vertex buffer size stable when a pooled slot changes to a smaller burst.
        // The index count controls how many quads are drawn this frame.
        mesh.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
        mesh.SetColors(colors, 0, colors.Length, MeshUpdateFlags.DontRecalculateBounds);
        mesh.SetUVs(1, shapes, 0, shapes.Length, MeshUpdateFlags.DontRecalculateBounds);
        mesh.SetTriangles(triangles, 0, count * 6, 0, false);
    }

    private void Add(Vector3 point, Vector3 right, Vector3 up, Color color, float opacity, int shape, float grain)
    {
        if (opacity <= 0.001f || count >= Capacity) return;
        int index = count++ * 4;
        vertices[index] = point - right - up;
        vertices[index + 1] = point - right + up;
        vertices[index + 2] = point + right + up;
        vertices[index + 3] = point + right - up;
        color.a = opacity;
        for (int i = 0; i < 4; i++)
        {
            colors[index + i] = color;
            shapes[index + i] = new Vector2(shape, grain);
        }
    }

    private float Pick(int index)
    {
        uint bits = unchecked(seed + (uint)index * 747796405u);
        bits = unchecked((bits ^ (bits >> 16)) * 2246822519u);
        return (bits >> 8) * (1f / 16777216f);
    }

    public void Dispose()
    {
        if (Application.isPlaying) Object.Destroy(mesh);
        else Object.DestroyImmediate(mesh);
    }
}
