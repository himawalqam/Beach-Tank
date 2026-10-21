using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Distant reinforcement silhouettes share baked meshes and authored paths; no agents, attacks or collision.
/// </summary>
public sealed class BeachReinforcementCrowd : MonoBehaviour
{
    private readonly List<Mesh> meshes = new List<Mesh>();
    private readonly List<Transform> figures = new List<Transform>();
    private readonly List<Vector3[]> routes = new List<Vector3[]>();
    private readonly List<int> corners = new List<int>();
    private Transform player;
    private bool advancing;

    public int FigureCount => figures.Count;

    public void SetAdvancing(bool value)
    {
        advancing = value;
        gameObject.SetActive(value);
    }

    public void Initialize(GameObject prefab, BeachSpawnGate[] gates, Vector3 focus, Transform avatar)
    {
        player = avatar;
        advancing = true;
        if (prefab == null || gates == null || player == null) return;
        NavMeshHit templatePoint;
        if (!NavMesh.SamplePosition(focus, out templatePoint, 4f, NavMesh.AllAreas)) return;
        GameObject source = Instantiate(prefab, templatePoint.position, Quaternion.identity);
        try
        {
            var actor = source.GetComponent<Animator>();
            if (actor != null)
            {
                actor.Rebind();
                actor.Update(0f);
            }

            source.SetActive(false);
            var skins = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins)
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                meshes.Add(mesh);
            }

            foreach (var gate in gates)
            {
                if (gate == null || gate.water || figures.Count >= 9) continue;
                NavMeshHit start;
                NavMeshHit end;
                var path = new NavMeshPath();
                if (!NavMesh.SamplePosition(gate.transform.position, out start, 4f, NavMesh.AllAreas) || !NavMesh.SamplePosition(focus, out end, 3f, NavMesh.AllAreas) || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    continue;
                }

                Vector3[] route = path.corners;
                if (route.Length < 2) continue;
                for (int i = 0; i < 3; i++)
                {
                    var figure = new GameObject("远处增援剪影");
                    figure.layer = 2;
                    figure.transform.SetParent(transform, false);
                    figure.transform.position = start.position;
                    for (int j = 0; j < skins.Length; j++)
                    {
                        var visual = new GameObject("Background mesh", typeof(MeshFilter), typeof(MeshRenderer));
                        visual.layer = 2;
                        visual.transform.SetParent(figure.transform, false);
                        visual.transform.localPosition = source.transform.InverseTransformPoint(skins[j].transform.position);
                        visual.transform.localRotation = Quaternion.Inverse(source.transform.rotation) * skins[j].transform.rotation;
                        visual.transform.localScale = Vector3.one;
                        visual.GetComponent<MeshFilter>().sharedMesh = meshes[j];
                        var renderer = visual.GetComponent<MeshRenderer>();
                        renderer.sharedMaterials = skins[j].sharedMaterials;
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }

                    Vector3 heading = (route[1] - route[0]).normalized;
                    Vector3 spread = Vector3.Cross(Vector3.up, heading) * (i - 1) * 1.2f;
                    NavMeshHit scattered;
                    if (NavMesh.SamplePosition(start.position + spread - heading * i * 0.8f, out scattered, 2f, NavMesh.AllAreas))
                    {
                        figure.transform.position = scattered.position;
                    }

                    figure.transform.position += Vector3.up * 1.2f;
                    figures.Add(figure.transform);
                    routes.Add(route);
                    corners.Add(1);
                    figure.transform.localScale = Vector3.one * (0.85f + i * 0.1f);
                }
            }
        }
        finally
        {
            if (Application.isPlaying)
            {
                Destroy(source);
            }
            else
            {
                DestroyImmediate(source);
            }
        }
    }

    private void Update()
    {
        if (!advancing || player == null || Time.deltaTime <= 0f) return;
        for (int i = 0; i < figures.Count; i++)
        {
            var figure = figures[i];
            var path = routes[i];
            int corner = corners[i];
            Vector3 bearing = path[corner] - figure.position;
            bearing.y = 0f;
            bool distant = Vector3.ProjectOnPlane(figure.position - player.position, Vector3.up).sqrMagnitude > 625f;
            figure.gameObject.SetActive(distant);
            if (!distant) continue;
            Vector3 desired = path[corner] + Vector3.up * (1.2f + Mathf.Sin(Time.time * 1.5f + i) * 0.12f);
            if (Vector3.ProjectOnPlane(desired - player.position, Vector3.up).sqrMagnitude < 784f) continue;
            figure.position = Vector3.MoveTowards(figure.position, desired, (1.2f + i % 3 * 0.15f) * Time.deltaTime);
            if (bearing.sqrMagnitude > 0.01f)
            {
                figure.rotation = Quaternion.LookRotation(bearing);
            }

            if (Vector3.Distance(figure.position, desired) < 0.3f && corner < path.Length - 1)
            {
                corners[i]++;
            }
        }
    }

    private void OnDestroy()
    {
        foreach (var mesh in meshes)
        {
            if (mesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(mesh);
                }
                else
                {
                    DestroyImmediate(mesh);
                }
            }
        }
    }
}
