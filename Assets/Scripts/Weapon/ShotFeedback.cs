using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Three cached trajectory slots plus muzzle / impact. No projectile physics or per-shot spawning.
/// </summary>
public sealed class ShotFeedback : MonoBehaviour
{
    [SerializeField]
    private Material effectMaterial;
    [SerializeField, ColorUsage(true, true)]
    private Color shotColor = new Color(3f, 2f, 0.4f, 1f);
    [SerializeField, Min(0.01f)]
    private float muzzleSize = 0.24f;
    [SerializeField, Min(0.001f)]
    private float tracerWidth = 0.025f;
    [SerializeField, Min(0.01f)]
    private float flashDuration = 0.08f;
    [SerializeField, Min(0.01f)]
    private float tracerDuration = 0.3f;
    [SerializeField, Min(1f)]
    private float maxTracerLength = 1000f;
    [SerializeField, Min(1f)]
    private float visualTravelSpeed = 120f;
    [SerializeField, Min(0.01f)]
    private float impactDuration = 0.3f;
    [SerializeField, Min(0.01f)]
    private float impactRadius = 0.35f;
    private const int TraceCapacity = 3;

    private sealed class Trace
    {
        public LineRenderer renderer;
        public Vector3 start;
        public Vector3 end;
        public float startedAt = float.NegativeInfinity;
        public float travelTime;
        public bool hasImpact;
        public bool impactShown;
        public BeachVfx.Cue impactCue;
        public Vector3 impactPoint;
        public Quaternion impactRotation;
        public float impactSize;
    }

    private Trace[] traces = new Trace[TraceCapacity];
    private int nextTrace;
    private Transform effectsRoot;
    private LineRenderer tracer;
    private MeshRenderer muzzleFlash;
    private MeshRenderer impactFlash;
    private Mesh sparkMesh;
    private Mesh impactMesh;
    private MaterialPropertyBlock tintBlock;
    private Camera viewCamera;
    private Transform muzzle;
    private Vector3 chargeTarget;
    private float chargeStartedAt;
    private float chargeDuration;
    private float shotAt = float.NegativeInfinity;
    private bool charging;
    private float impactSize;
    private float impactAt = float.NegativeInfinity;
    private Vector3 impactWorldPoint;
    private Quaternion impactWorldRotation;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake() => Initialize();

    public void Initialize()
    {
        if (effectsRoot != null || effectMaterial == null) return;
        effectsRoot = new GameObject("ShotVisuals").transform;
        effectsRoot.SetParent(transform, false);
        viewCamera = Camera.main;
        tintBlock = new MaterialPropertyBlock();
        sparkMesh = CreateSparkMesh();
        impactMesh = CreateImpactMesh();
        muzzleFlash = CreateSpark("MuzzleFlash");
        impactFlash = CreateSpark("ImpactFlash");
        impactFlash.GetComponent<MeshFilter>().sharedMesh = impactMesh;
        for (int i = 0; i < traces.Length; i++)
        {
            var line = new GameObject("Trajectory" + i);
            line.transform.SetParent(effectsRoot, false);
            var renderer = line.AddComponent<LineRenderer>();
            renderer.sharedMaterial = effectMaterial;
            renderer.useWorldSpace = true;
            renderer.positionCount = 2;
            renderer.alignment = LineAlignment.View;
            renderer.numCapVertices = 3;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            traces[i] = new Trace {
                renderer = renderer
            };
        }

        tracer = traces[0].renderer;
        HideAll();
    }

    public void PreparePattern(int projectiles)
    {
        Initialize();
        if (effectsRoot == null) return;
        int desired = projectiles > 1 ? 16 : 6;
        if (traces.Length >= desired) return;
        int previous = traces.Length;
        System.Array.Resize(ref traces, desired);
        for (int i = previous; i < desired; i++)
        {
            var go = new GameObject("Trajectory" + i);
            go.transform.SetParent(effectsRoot, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = effectMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            traces[i] = new Trace {
                renderer = line
            };
        }
    }

    public void ShowShot(
        Transform firePoint,
        Vector3 endPoint,
        bool hitSurface,
        bool damagedTarget,
        Vector3 surfaceNormal = default,
        bool emitMuzzle = true,
        bool waterSurface = false,
        bool impactAlreadyPresented = false
    )
    {
        Initialize();
        if (effectsRoot == null || firePoint == null) return;
        effectsRoot.gameObject.SetActive(true);
        charging = false;
        muzzle = firePoint;
        if (emitMuzzle)
        {
            BeachVfx.Play(BeachVfx.Cue.Muzzle, firePoint.position, firePoint.forward);
        }

        shotAt = Time.time;
        SetTint(muzzleFlash, shotColor);
        muzzleFlash.enabled = false;
        PositionMuzzle(muzzleSize);
        // Preserve the actual hit distance while the visible tracer travels as a short segment.
        Vector3 offset = hitSurface ? endPoint - firePoint.position : Vector3.ClampMagnitude(endPoint - firePoint.position, maxTracerLength);
        Trace trace = traces[nextTrace];
        if (trace.hasImpact && !trace.impactShown)
        {
            PresentImpact(trace, Time.time);
        }

        nextTrace = (nextTrace + 1) % traces.Length;
        trace.start = firePoint.position;
        trace.end = trace.start + offset;
        trace.startedAt = Time.time;
        trace.travelTime = Mathf.Clamp(offset.magnitude / visualTravelSpeed, 0.04f, Mathf.Min(0.22f, tracerDuration * 0.7f));
        UpdateTrace(trace, 0f);
        trace.hasImpact = hitSurface && (!impactAlreadyPresented || waterSurface);
        trace.impactCue = waterSurface ? BeachVfx.Cue.WaterImpact : BeachVfx.Cue.Impact;
        trace.impactShown = false;
        if (hitSurface)
        {
            trace.impactSize = impactRadius * (damagedTarget ? 1.25f : 1f);
            trace.impactPoint = endPoint + surfaceNormal.normalized * 0.04f;
            if (surfaceNormal.sqrMagnitude > 0.01f)
            {
                trace.impactRotation = Quaternion.LookRotation(surfaceNormal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }
            else
            {
                trace.impactRotation = viewCamera != null ? viewCamera.transform.rotation : Quaternion.identity;
            }
        }
    }

    public void BeginCharge(Transform firePoint, Vector3 aimPoint, float duration)
    {
        Initialize();
        if (effectsRoot == null || firePoint == null) return;
        muzzle = firePoint;
        chargeTarget = aimPoint;
        chargeStartedAt = Time.time;
        chargeDuration = Mathf.Max(0.01f, duration);
        charging = true;
        impactFlash.enabled = false;
        muzzleFlash.enabled = true;
        tracer.enabled = true;
        tracer = traces[0].renderer;
        tracer.startWidth = tracer.endWidth = 0.012f;
        tracer.startColor = tracer.endColor = new Color(shotColor.r, shotColor.g, shotColor.b, 0.2f);
        SetTint(muzzleFlash, shotColor);
        UpdateCharge();
    }

    public void CancelCharge()
    {
        if (!charging) return;
        charging = false;
        shotAt = float.NegativeInfinity;
        impactAt = float.NegativeInfinity;
        foreach (Trace trace in traces)
        {
            if (trace != null)
            {
                trace.startedAt = float.NegativeInfinity;
                trace.hasImpact = false;
            }
        }

        HideAll();
    }

    private void LateUpdate() => TickVisuals(Time.time);

    public void TickVisuals(float now)
    {
        if (effectsRoot == null) return;
        for (int i = 0; i < traces.Length; i++)
        {
            if (charging && i == 0) continue;
            Trace trace = traces[i];
            float age = now - trace.startedAt;
            trace.renderer.enabled = age >= 0f && age < tracerDuration && (trace.end - trace.start).sqrMagnitude > 0.0001f;
            if (trace.renderer.enabled)
            {
                UpdateTrace(trace, age);
            }

            if (trace.hasImpact && !trace.impactShown && !float.IsNegativeInfinity(trace.startedAt) && age >= trace.travelTime)
            {
                PresentImpact(trace, trace.startedAt + trace.travelTime);
            }
        }

        if (charging)
        {
            if (muzzle == null)
            {
                CancelCharge();
                return;
            }

            UpdateCharge();
            return;
        }

        float elapsed = Time.time - shotAt;
        muzzleFlash.enabled = false;
        // Authored textured particle flash owns normal firing; mesh remains for windup only.
        if (muzzleFlash.enabled)
        {
            PositionMuzzle(muzzleSize * (1f - elapsed / flashDuration));
        }

        float impactAge = now - impactAt;
        impactFlash.enabled = impactAge >= 0f && impactAge < impactDuration;
        if (impactFlash.enabled)
        {
            // The renderer is pooled under the moving weapon, but impacts stay on the hit surface.
            impactFlash.transform.SetPositionAndRotation(impactWorldPoint, impactWorldRotation);
            float progress = Mathf.Clamp01(impactAge / impactDuration);
            impactFlash.transform.localScale = Vector3.one * impactSize * Mathf.Lerp(0.8f, 1.7f, progress);
            SetTint(impactFlash, new Color(3f, 1.6f, 0.4f, 1f - progress));
        }
    }

    private void PresentImpact(Trace trace, float arrivedAt)
    {
        trace.impactShown = true;
        Vector3 normal = trace.impactRotation * Vector3.forward;
        if (trace.impactCue == BeachVfx.Cue.WaterImpact)
        {
            BeachVfx.Play(trace.impactCue, trace.impactPoint, normal);
            return;
        }
        if (BeachVfx.PlayCombat(BeachVfx.Cue.CombatHit, trace.impactPoint, normal, trace.impactSize * 2.6f,
            new Color(1f, 0.73f, 0.41f), BeachImpactLook.Surface)) return;
        if (arrivedAt < impactAt) return;
        impactAt = arrivedAt;
        impactSize = trace.impactSize;
        impactWorldPoint = trace.impactPoint;
        impactWorldRotation = trace.impactRotation;
    }

    private void UpdateTrace(Trace trace, float elapsed)
    {
        float progress = Mathf.Clamp01(elapsed / trace.travelTime);
        float alpha = 1f - Mathf.Clamp01((elapsed - trace.travelTime) / Mathf.Max(0.01f, tracerDuration - trace.travelTime));
        float tail = Mathf.Max(0f, progress - 3f / Mathf.Max(3f, (trace.end - trace.start).magnitude));
        trace.renderer.SetPosition(0, Vector3.Lerp(trace.start, trace.end, tail));
        // A visible short leading segment avoids a zero-length flash on the first frame.
        trace.renderer.SetPosition(1, Vector3.Lerp(trace.start, trace.end, Mathf.Max(0.025f, progress)));
        trace.renderer.startWidth = tracerWidth;
        trace.renderer.endWidth = tracerWidth * 0.75f;
        trace.renderer.startColor = new Color(shotColor.r, shotColor.g, shotColor.b, alpha * 0.7f);
        trace.renderer.endColor = new Color(shotColor.r, shotColor.g, shotColor.b, alpha);
        trace.renderer.enabled = (trace.end - trace.start).sqrMagnitude > 0.0001f;
    }

    private void UpdateCharge()
    {
        float progress = Mathf.Clamp01((Time.time - chargeStartedAt) / chargeDuration);
        PositionMuzzle(Mathf.Lerp(muzzleSize * 0.2f, muzzleSize * 0.6f, progress));
        tracer.SetPosition(0, muzzle.position);
        tracer.SetPosition(1, muzzle.position + Vector3.ClampMagnitude(chargeTarget - muzzle.position, maxTracerLength));
    }

    private void PositionMuzzle(float size)
    {
        muzzleFlash.transform.position = muzzle.position + muzzle.forward * 0.035f;
        muzzleFlash.transform.localScale = new Vector3(size * 1.6f, size * 0.65f, size);
        FaceCamera(muzzleFlash.transform);
        if (viewCamera != null)
        {
            Vector3 projected = viewCamera.transform.InverseTransformDirection(muzzle.forward);
            float angle = Mathf.Atan2(projected.y, projected.x) * Mathf.Rad2Deg;
            muzzleFlash.transform.rotation *= Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void FaceCamera(Transform graphic)
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }

        if (viewCamera != null)
        {
            graphic.rotation = viewCamera.transform.rotation;
        }
    }

    private MeshRenderer CreateSpark(string objectName)
    {
        var go = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(effectsRoot, false);
        go.GetComponent<MeshFilter>().sharedMesh = sparkMesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = effectMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private void SetTint(Renderer renderer, Color color)
    {
        tintBlock.SetColor(BaseColorId, color);
        renderer.SetPropertyBlock(tintBlock);
    }

    private static Mesh CreateSparkMesh()
    {
        const int points = 16;
        var vertices = new Vector3[points * 2 + 1];
        var colors = new Color[points * 2 + 1];
        var triangles = new int[points * 9];
        colors[0] = Color.white;
        for (int i = 0; i < points; i++)
        {
            float angle = i * Mathf.PI * 2f / points;
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            int inner = i + 1;
            int outer = i + points + 1;
            int nextInner = (i + 1) % points + 1;
            int nextOuter = nextInner + points;
            vertices[inner] = radial * 0.2f;
            vertices[outer] = radial * (i % 4 == 0 ? 1f : 0.48f);
            colors[inner] = new Color(1f, 1f, 1f, 0.65f);
            colors[outer] = new Color(1f, 1f, 1f, 0f);
            int t = i * 9;
            triangles[t] = 0;
            triangles[t + 1] = inner;
            triangles[t + 2] = nextInner;
            triangles[t + 3] = inner;
            triangles[t + 4] = outer;
            triangles[t + 5] = nextOuter;
            triangles[t + 6] = inner;
            triangles[t + 7] = nextOuter;
            triangles[t + 8] = nextInner;
        }

        var mesh = new Mesh {
            name = "ReusableShotSpark"
        };
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void HideAll()
    {
        foreach (Trace trace in traces)
        {
            if (trace != null)
            {
                trace.renderer.enabled = false;
            }
        }

        if (muzzleFlash != null)
        {
            muzzleFlash.enabled = false;
        }

        if (impactFlash != null)
        {
            impactFlash.enabled = false;
        }
    }

    private static Mesh CreateImpactMesh()
    {
        const int segments = 16;
        var vertices = new Vector3[1 + segments * 3 + 9];
        var colors = new Color[vertices.Length];
        var triangles = new int[segments * 9 + 9];
        colors[0] = Color.white;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            int core = 1 + i;
            int inner = 1 + segments + i;
            int outer = 1 + segments * 2 + i;
            int nextCore = 1 + (i + 1) % segments;
            int nextInner = nextCore + segments;
            int nextOuter = nextInner + segments;
            vertices[core] = radial * 0.18f;
            colors[core] = new Color(1f, 1f, 1f, 0.75f);
            vertices[inner] = radial * 0.44f;
            colors[inner] = new Color(1f, 1f, 1f, 0.3f);
            vertices[outer] = radial * 0.6f;
            colors[outer] = new Color(1f, 1f, 1f, 0f);
            int t = i * 9;
            triangles[t] = 0;
            triangles[t + 1] = core;
            triangles[t + 2] = nextCore;
            triangles[t + 3] = inner;
            triangles[t + 4] = outer;
            triangles[t + 5] = nextOuter;
            triangles[t + 6] = inner;
            triangles[t + 7] = nextOuter;
            triangles[t + 8] = nextInner;
        }

        for (int i = 0; i < 3; i++)
        {
            float angle = (i * 125f + 15f) * Mathf.Deg2Rad;
            Vector3 axis = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 side = new Vector3(-axis.y, axis.x, 0f) * 0.025f;
            int v = 1 + segments * 3 + i * 3;
            vertices[v] = axis * 0.25f + side;
            vertices[v + 1] = axis * 0.25f - side;
            vertices[v + 2] = axis * (0.8f + i * 0.1f);
            colors[v] = colors[v + 1] = new Color(1f, 1f, 1f, 0.8f);
            colors[v + 2] = new Color(1f, 1f, 1f, 0f);
            int t = segments * 9 + i * 3;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
        }

        var mesh = new Mesh {
            name = "ReusableImpactRing"
        };
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDisable()
    {
        charging = false;
        shotAt = float.NegativeInfinity;
        impactAt = float.NegativeInfinity;
        foreach (Trace trace in traces)
        {
            if (trace != null)
            {
                trace.startedAt = float.NegativeInfinity;
                trace.hasImpact = false;
            }
        }

        HideAll();
    }

    private void OnDestroy()
    {
        Release(effectsRoot != null ? effectsRoot.gameObject : null);
        Release(sparkMesh);
        Release(impactMesh);
    }

    private static void Release(Object item)
    {
        if (item == null) return;
        if (Application.isPlaying)
        {
            Destroy(item);
        }
        else
        {
            DestroyImmediate(item);
        }
    }
}
