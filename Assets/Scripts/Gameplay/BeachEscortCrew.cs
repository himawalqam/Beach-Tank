using UnityEngine;

/// <summary>
/// Dock work follows the escort clock, including interruptions and checkpoint resets.
/// </summary>
public sealed class BeachEscortCrew : MonoBehaviour
{
    private const float WalkStrideMeters = 1.1f;
    private static readonly string[] ArmNames = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" };
    private readonly GameObject[] sailors = new GameObject[3];
    private readonly GameObject[] cargo = new GameObject[3];
    private readonly Vector3[] starts = new Vector3[3];
    private readonly Vector3[] destinations = new Vector3[3];
    private readonly Transform[,] arms = new Transform[3, 6];
    private GameObject dock;
    private Transform vessel;
    private GameObject prefab;
    private AnimationClip idle;
    private AnimationClip walk;
    private GameObject cratePrefab;
    private GameObject dockPrefab;
    private int chapter;
    private float animationClock;
    private bool working;

    public int SailorCount => sailors.Length;

    public void Initialize(Transform model, int chapterId)
    {
        vessel = model;
        chapter = chapterId;
        prefab = Resources.Load<GameObject>("BeachCrew/Sailor");
        idle = Resources.Load<AnimationClip>("BeachCrew/Idle");
        walk = Resources.Load<AnimationClip>("BeachCrew/Walk");
        cratePrefab = Resources.Load<GameObject>("BeachCampaign/Models/crate");
        dockPrefab = Resources.Load<GameObject>("BeachCampaign/Models/structure-platform-dock");
    }

    public void BeginDock(Vector3 shore)
    {
        ResetDock();
        if (prefab == null || vessel == null || cratePrefab == null || dockPrefab == null) return;
        dock = new GameObject("Working dock · crew boarding");
        dock.transform.SetParent(transform, false);
        // Both authored escort hulls have their main deck at model-local Y = 2.1.
        Vector3 deck = vessel.TransformPoint(Vector3.up * 2.1f);
        Vector3 towardShore = shore - deck;
        towardShore.y = 0f;
        towardShore.Normalize();
        Vector3 edge = deck + towardShore * 1.15f;
        Vector3 landing = shore + Vector3.up * 0.12f;
        Vector3 span = edge - landing;
        int segments = Mathf.Max(1, Mathf.CeilToInt(span.magnitude / 2.4f));
        for (int i = 0; i < segments; i++)
        {
            var pier = FittedModel(dockPrefab, dock.transform, new Vector3(1.6f, 0.8f, span.magnitude / segments));
            pier.name = "Boarding gangway " + (i + 1);
            // Align the dock's walking planks, rather than the tops of its posts, with the route.
            pier.transform.position = Vector3.Lerp(landing, edge, (i + 0.5f) / segments) - Vector3.up * 0.145f;
            pier.transform.rotation = Quaternion.LookRotation(span);
        }
        Vector3 lateral = Vector3.Cross(Vector3.up, towardShore);
        for (int i = 0; i < sailors.Length; i++)
        {
            sailors[i] = Instantiate(prefab, dock.transform);
            sailors[i].name = chapter == 9 ? "港口搬运工 " + (i + 1) : "撤离海员 " + (i + 1);
            starts[i] = Vector3.Lerp(edge, landing, Mathf.Min(0.8f, 3.2f / Mathf.Max(0.1f, span.magnitude)))
                + lateral * ((i - 1) * 0.38f);
            destinations[i] = deck - towardShore * 0.3f + lateral * ((i - 1) * 0.58f);
            sailors[i].transform.position = starts[i];
            foreach (var bone in sailors[i].GetComponentsInChildren<Transform>())
            {
                for (int b = 0; b < ArmNames.Length; b++)
                {
                    if (bone.name == ArmNames[b]) arms[i, b] = bone;
                }
            }
            if (chapter == 9)
            {
                cargo[i] = FittedModel(cratePrefab, sailors[i].transform, Vector3.one * 0.46f);
                cargo[i].name = "Carried supply crate";
                cargo[i].transform.localPosition = new Vector3(0f, 0.95f, 0.35f);
            }
        }
        working = true;
        ShowProgress(0f, 0f);
    }

    public void ShowProgress(float progress, float delta)
    {
        if (dock == null) return;
        working = true;
        animationClock += Mathf.Max(0f, delta);
        Vector3 direction = destinations[1] - starts[1];
        for (int i = 0; i < sailors.Length; i++)
        {
            if (sailors[i] == null) continue;
            float local = Mathf.Clamp01((progress - i * 0.12f) / 0.68f);
            var actor = sailors[i].transform;
            Vector3 position = Vector3.Lerp(starts[i], destinations[i], local);
            bool moving = (position - actor.position).sqrMagnitude > 0.00000001f && local < 1f;
            var clip = moving ? walk : idle;
            // The escort clock can pause or seek; stride follows the route's actual displacement.
            float sampleTime = moving && walk != null
                ? Vector3.Distance(starts[i], position) / WalkStrideMeters * walk.length
                : animationClock;
            if (clip != null && clip.length > 0f) clip.SampleAnimation(sailors[i], sampleTime % clip.length);
            actor.position = position;
            if (direction.sqrMagnitude > 0.01f) actor.rotation = Quaternion.LookRotation(direction);
            if (cargo[i] != null && local < 1f)
            {
                HoldCrate(i, actor);
            }
            if (cargo[i] != null && local >= 1f)
            {
                cargo[i].transform.SetParent(vessel, true);
                cargo[i].transform.position = destinations[i] + Vector3.up * 0.24f;
            }
        }
    }

    private void HoldCrate(int index, Transform actor)
    {
        for (int side = 0; side < 2; side++)
        {
            var upper = arms[index, side * 3];
            var forearm = arms[index, side * 3 + 1];
            var hand = arms[index, side * 3 + 2];
            if (upper == null || forearm == null || hand == null) continue;
            Vector3 grip = actor.TransformPoint(new Vector3(side == 0 ? -0.25f : 0.25f, 0.93f, 0.35f));
            Vector3 offset = grip - upper.position;
            float a = Vector3.Distance(upper.position, forearm.position);
            float b = Vector3.Distance(forearm.position, hand.position);
            float distance = Mathf.Clamp(offset.magnitude, 0.01f, Mathf.Max(0.01f, a + b - 0.001f));
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 bend = Vector3.ProjectOnPlane(-actor.up + actor.right * (side == 0 ? -0.3f : 0.3f), offset.normalized).normalized;
            Vector3 elbow = upper.position + offset.normalized * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(forearm.position - upper.position, elbow - upper.position) * upper.rotation;
            forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position, grip - forearm.position) * forearm.rotation;
        }
    }

    public void Pause()
    {
        if (!working) return;
        working = false;
        for (int i = 0; i < sailors.Length; i++)
        {
            var actor = sailors[i];
            if (actor != null && idle != null) idle.SampleAnimation(actor, 0f);
            if (actor != null && cargo[i] != null && cargo[i].transform.parent == actor.transform)
            {
                HoldCrate(i, actor.transform);
            }
        }
    }

    public void TickAboard(float delta)
    {
        if (dock != null || idle == null) return;
        animationClock += Mathf.Max(0f, delta);
        foreach (var actor in sailors)
        {
            if (actor != null) idle.SampleAnimation(actor, animationClock % idle.length);
        }
    }

    public void FinishDock()
    {
        ShowProgress(1f, 0f);
        // Once aboard, crew and crates travel with the rocking vessel.
        foreach (var actor in sailors)
        {
            if (actor != null) actor.transform.SetParent(vessel, true);
        }
        if (dock != null) Remove(dock);
        dock = null;
        working = false;
    }

    public void ResetDock()
    {
        foreach (var actor in sailors)
        {
            if (actor != null) Remove(actor);
        }
        foreach (var crate in cargo)
        {
            if (crate != null) Remove(crate);
        }
        if (dock != null) Remove(dock);
        dock = null;
        animationClock = 0f;
        working = false;
    }

    private static GameObject FittedModel(GameObject source, Transform parent, Vector3 size)
    {
        var root = new GameObject(source.name);
        root.transform.SetParent(parent, false);
        var model = Instantiate(source, root.transform);
        Bounds bounds;
        if (BeachCollisionGeometry.TryLocalBounds(model, out bounds))
        {
            Vector3 scale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            model.transform.localScale = scale;
            model.transform.localPosition = -Vector3.Scale(bounds.center, scale);
        }
        foreach (var body in model.GetComponentsInChildren<Collider>())
        {
            body.enabled = false;
        }
        return root;
    }

    private static void Remove(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }

    private void OnDestroy() => ResetDock();
}
