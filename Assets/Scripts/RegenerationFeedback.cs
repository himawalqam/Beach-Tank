using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One cached ring and three tiny rising plus signs; no particles or spawning per heal.
/// </summary>
public sealed class RegenerationFeedback : MonoBehaviour
{
    [SerializeField]
    private Material effectMaterial;
    [SerializeField]
    private Color color = new Color(0.25f, 1f, 0.65f, 0.45f);
    private Transform root;
    private LineRenderer ring;
    private readonly Transform[] signs = new Transform[3];
    private Mesh plusMesh;
    private Camera view;
    private Vector3 feet;
    private bool healing;

    private void Awake() => Initialize();

    public void Initialize()
    {
        if (root != null || effectMaterial == null) return;
        root = new GameObject("RecoveryVisuals").transform;
        root.SetParent(transform, false);
        ring = new GameObject("RecoveryRing").AddComponent<LineRenderer>();
        ring.transform.SetParent(root, false);
        ring.sharedMaterial = effectMaterial;
        ring.useWorldSpace = true;
        ring.loop = true;
        ring.positionCount = 32;
        ring.startWidth = ring.endWidth = 0.018f;
        ring.startColor = ring.endColor = color;
        ring.shadowCastingMode = ShadowCastingMode.Off;
        ring.receiveShadows = false;
        plusMesh = new Mesh {
            name = "RecoveryPlus"
        };
        plusMesh.vertices = new[] {
            new Vector3(-0.5f, -0.12f, 0f),
            new Vector3(0.5f, -0.12f, 0f),
            new Vector3(0.5f, 0.12f, 0f),
            new Vector3(-0.5f, 0.12f, 0f),
            new Vector3(-0.12f, -0.5f, 0f),
            new Vector3(0.12f, -0.5f, 0f),
            new Vector3(0.12f, 0.5f, 0f),
            new Vector3(-0.12f, 0.5f, 0f)
        };
        plusMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
        plusMesh.RecalculateBounds();
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", color);
        for (int i = 0; i < signs.Length; i++)
        {
            var go = new GameObject("RecoveryPlus", typeof(MeshFilter), typeof(MeshRenderer));
            signs[i] = go.transform;
            signs[i].SetParent(root, false);
            signs[i].localScale = Vector3.one * 0.1f;
            go.GetComponent<MeshFilter>().sharedMesh = plusMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = effectMaterial;
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        view = Camera.main;
        root.gameObject.SetActive(false);
    }

    public void SetHealing(bool value, Vector3 footPosition)
    {
        Initialize();
        healing = value;
        feet = footPosition;
        if (root != null)
        {
            root.gameObject.SetActive(value);
        }
    }

    private void LateUpdate()
    {
        if (!healing || root == null) return;
        float radius = 0.42f + Mathf.Sin(Time.time * 2f) * 0.035f;
        for (int i = 0; i < 32; i++)
        {
            float angle = i * Mathf.PI / 16f;
            ring.SetPosition(i, feet + new Vector3(Mathf.Cos(angle) * radius, 0.05f, Mathf.Sin(angle) * radius));
        }

        for (int i = 0; i < signs.Length; i++)
        {
            float phase = Mathf.Repeat(Time.time * 0.45f + i / 3f, 1f);
            float angle = i * Mathf.PI * 2f / 3f;
            signs[i].position = feet + new Vector3(Mathf.Cos(angle) * 0.38f, 0.2f + phase * 0.9f, Mathf.Sin(angle) * 0.38f);
            signs[i].localScale = Vector3.one * (0.1f * Mathf.Sin(phase * Mathf.PI));
            if (view != null)
            {
                signs[i].rotation = view.transform.rotation;
            }
        }
    }

    private void OnDisable()
    {
        if (root != null)
        {
            root.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (root != null)
        {
            Destroy(root.gameObject);
        }

        if (plusMesh != null)
        {
            Destroy(plusMesh);
        }
    }
}
