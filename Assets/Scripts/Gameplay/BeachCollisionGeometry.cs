using UnityEngine;

/// <summary>
/// Fit in root coordinates, so rotated child meshes never inflate a collider twice.
/// </summary>
public static class BeachCollisionGeometry
{
    public static bool TryLocalBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer.GetComponent<TMPro.TMP_Text>() != null || renderer.GetComponent<TMPro.TMP_SubMesh>() != null)
            {
                continue;
            }

            Bounds local;
            var skin = renderer as SkinnedMeshRenderer;
            var filter = renderer.GetComponent<MeshFilter>();
            if (skin != null)
            {
                local = skin.localBounds;
            }
            else if (filter != null && filter.sharedMesh != null)
            {
                local = filter.sharedMesh.bounds;
            }
            else
            {
                continue;
            }

            Matrix4x4 matrix = root.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(
                    local.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)
                ));
                if (!found)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }
        }

        return found;
    }

    public static void FitBox(GameObject root, BoxCollider collider)
    {
        Bounds bounds;
        if (!TryLocalBounds(root, out bounds)) return;
        collider.center = bounds.center;
        collider.size = Vector3.Max(bounds.size, Vector3.one * 0.08f);
        collider.isTrigger = false;
        collider.enabled = true;
    }
}
