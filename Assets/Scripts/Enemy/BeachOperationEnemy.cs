using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A marked saboteur is steered by the existing AI tick; other enemies retain player targeting.
/// </summary>
public sealed class BeachOperationEnemy : MonoBehaviour
{
    private EnemyAI ai;
    private Health health;
    private Transform station;
    private Action<BeachOperationEnemy, bool> resolved;
    private bool finished;
    private float attackClock;
    private LineRenderer marker;
    private EnemyDirector director;
    private GameObject equipment;
    private bool courier;
    private Vector3 courierA;
    private Vector3 courierB;
    private float courierClock;

    public void ConfigureCourier(Vector3 first, Vector3 second)
    {
        courier = true;
        courierA = first;
        courierB = second;
        courierClock = 0f;
    }

    public BeachEncounterRole Role { get; private set; }

    public bool Resolved => finished;

    public void Initialize(
        EnemyAI owner,
        BeachEncounterRole role,
        Transform target,
        Action<BeachOperationEnemy, bool> callback,
        EnemyDirector ownerDirector = null
    )
    {
        Detach();
        director = ownerDirector;
        courier = false;
        ai = owner;
        health = GetComponent<Health>();
        Role = role;
        station = target;
        resolved = callback;
        finished = false;
        attackClock = 0f;
        health.OnDeath += Died;
        ai.BindOperation(this);
        if (marker == null)
        {
            var root = new GameObject("任务目标菱形");
            root.transform.SetParent(transform, false);
            marker = root.AddComponent<LineRenderer>();
        }

        marker.enabled = true;
        marker.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        marker.useWorldSpace = false;
        marker.positionCount = 5;
        marker.widthMultiplier = 0.12f;
        marker.startColor = marker.endColor = new Color(1f, 0.5f, 0.1f);
        marker.SetPositions(new[] { new Vector3(0, 3, 0), new Vector3(-0.6f, 3.6f, 0), new Vector3(0, 4.2f, 0), new Vector3(0.6f, 3.6f, 0), new Vector3(0, 3, 0) });
        marker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        marker.receiveShadows = false;
        if (equipment == null)
        {
            equipment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            equipment.name = "破坏装置";
            equipment.transform.SetParent(transform, false);
            equipment.transform.localPosition = new Vector3(0, 1.4f, -0.5f);
            equipment.transform.localScale = new Vector3(0.7f, 0.8f, 0.4f);
            var collider = equipment.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying)
            {
                Destroy(collider);
            }
            else
            {
                DestroyImmediate(collider);
            }

            equipment.GetComponent<Renderer>().sharedMaterial = marker.sharedMaterial;
        }

        equipment.SetActive(role == BeachEncounterRole.Saboteur);
    }

    public bool Tick(float delta)
    {
        if (courier && Role == BeachEncounterRole.Commander && !finished)
        {
            if (delta <= 0f || ai.OperationInterrupted || health.IsDead) return true;
            courierClock += delta;
            float phase = Mathf.Repeat(courierClock, 10f);
            if (phase < 4f)
            {
                ai.ArchetypeMove(courierA);
            }
            else if (phase < 5f)
            {
                ai.ArchetypeStop();
            }
            else if (phase < 9f)
            {
                ai.ArchetypeMove(courierB);
            }
            else
            {
                ai.ArchetypeStop();
            }

            return true;
        }

        if (finished || Role != BeachEncounterRole.Saboteur || station == null) return false;
        if (delta <= 0f || ai.OperationInterrupted || health.IsDead)
        {
            attackClock = 0f;
            return true;
        }

        var body = station.GetComponent<Collider>();
        Vector3 nearest = body != null ? body.ClosestPoint(transform.position + Vector3.up) : station.position;
        Vector3 outward = transform.position - nearest;
        outward.y = 0f;
        Vector3 goal = nearest + (outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward) * 0.8f;
        NavMeshHit ground;
        if (NavMesh.SamplePosition(goal, out ground, 2f, NavMesh.AllAreas))
        {
            goal = ground.position;
        }

        Vector3 offset = nearest - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude > 2.3f * 2.3f)
        {
            attackClock = 0f;
            ai.ArchetypeMove(goal);
        }
        else
        {
            ai.ArchetypeStop();
            ai.ArchetypeFace(offset);
            attackClock += delta;
            if (attackClock >= 1.8f)
            {
                finished = true;
                resolved?.Invoke(this, false);
                // Task exits are explicitly counted, without emitting death/reward/build events.
                if (director != null)
                {
                    director.RemoveMissionEnemy(gameObject, BeachEnemyExitReason.Sabotage);
                }
                else
                {
                    var reward = GetComponent<BeachEnemyReward>();
                    if (reward != null)
                    {
                        reward.Suppress();
                    }

                    gameObject.SetActive(false);
                }
            }
        }

        return true;
    }

    private void Died()
    {
        if (finished) return;
        finished = true;
        resolved?.Invoke(this, true);
    }

    public void Detach()
    {
        if (health != null)
        {
            health.OnDeath -= Died;
            health.SetMissionDamageGate(null);
        }

        if (ai != null)
        {
            ai.BindOperation(null);
        }

        resolved = null;
        station = null;
        if (marker != null)
        {
            marker.enabled = false;
        }

        if (equipment != null)
        {
            equipment.SetActive(false);
        }

        finished = true;
    }

    private void OnDisable() => Detach();
}
