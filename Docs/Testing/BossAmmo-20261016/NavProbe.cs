using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;

public static class BossNavProbe
{
    public static string Run()
    {
        var center = new Vector3(15000, 0, 15000);
        var settings = NavMesh.GetSettingsByID(0);
        var source = new NavMeshBuildSource {
            shape = NavMeshBuildSourceShape.Box,
            size = new Vector3(60, 0.6f, 60),
            transform = Matrix4x4.TRS(center - Vector3.up * 0.3f, Quaternion.identity, Vector3.one)
        };
        var data = NavMeshBuilder.BuildNavMeshData(
            settings,
            new List<NavMeshBuildSource> { source },
            new Bounds(center, new Vector3(70, 20, 70)),
            Vector3.zero,
            Quaternion.identity
        );
        var mesh = NavMesh.AddNavMeshData(data);
        var plain = new GameObject("Nav diagnostic");
        GameObject clone = null;
        try
        {
            NavMeshHit floor;
            bool sampled = NavMesh.SamplePosition(center, out floor, 2, NavMesh.AllAreas);
            plain.transform.position = floor.position;
            var agent = plain.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.enabled = true;
            string a = "settings=" + settings.agentTypeID + " sampled=" + sampled + " plain=" + agent.Warp(floor.position) + " on=" + agent.isOnNavMesh;
            clone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/BossDragons/DragonNightmare_Boss.prefab"));
            var real = clone.GetComponent<NavMeshAgent>();
            clone.SetActive(true);
            real.enabled = false;
            clone.transform.position = floor.position;
            real.enabled = true;
            var filter = new NavMeshQueryFilter {
                agentTypeID = real.agentTypeID,
                areaMask = real.areaMask
            };
            NavMeshHit match;
            bool exact = NavMesh.SamplePosition(center, out match, 2, filter);
            return a + " real=" + real.Warp(floor.position) + " on=" + real.isOnNavMesh + " enabled=" + real.isActiveAndEnabled + " mask=" + real.areaMask + " type=" + real.agentTypeID + " scale=" + clone.transform.lossyScale + " filter=" + exact;
        }
        finally
        {
            Object.DestroyImmediate(plain);
            if (clone != null)
            {
                Object.DestroyImmediate(clone);
            }

            mesh.Remove();
            Object.DestroyImmediate(data);
        }
    }
}
