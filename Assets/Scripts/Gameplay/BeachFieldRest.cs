using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A quiet, optional local detour after a completed objective. Support belongs only to this run.
/// </summary>
public sealed class BeachFieldRest
{
    private readonly GameObject[] points = new GameObject[3];
    private readonly TextMeshPro[] labels = new TextMeshPro[3];
    private readonly GameObject[] sailors = new GameObject[2];
    private GameObject root;
    private Transform player;
    private AnimationClip idle;
    private Material markerMaterial;
    private bool ownsMaterial;
    private float animationClock;
    private string aftermath;

    public bool Active { get; private set; }
    public bool ContinueRequested { get; private set; }
    public int Choice { get; private set; }
    public int StageId { get; private set; }
    public Vector3 ExitPosition { get; private set; }
    public Vector3 MedicalPosition { get; private set; }
    public Vector3 SupplyPosition { get; private set; }
    public bool ExitIsFallback { get; private set; }
    public bool HasMedicalPoint => points[1] != null;
    public bool HasSupplyPoint => points[2] != null;
    public string Status => Choice == 0 ? "安全探索 · 支援可选，随时继续" : Choice == 1 ? "安全探索 · 已获医疗支持" : "安全探索 · 已获物资支持";
    public string Action => NearbyPoint == 0 ? "继续行动" : NearbyPoint == 1 ? "协助海员 · 恢复25%生命" : NearbyPoint == 2 ? "回收物资 · 备弹+30" : null;
    public string Hint => NearbyPoint == 0 ? aftermath + "\n可跳过支援，继续下一段行动。" : "医疗与物资只能选择一项 · 免费 · 本次行动有效";

    public string Directions
    {
        get
        {
            if (player == null) return "靠近交接海员，互动继续；支援可以跳过。";
            string directions = "交接海员 " + DistanceTo(ExitPosition) + "m";
            if (Choice == 0 && HasMedicalPoint) directions += " · 医护 " + DistanceTo(MedicalPosition) + "m";
            if (Choice == 0 && HasSupplyPoint) directions += " · 物资 " + DistanceTo(SupplyPosition) + "m";
            return directions;
        }
    }

    private int NearbyPoint
    {
        get
        {
            if (!Active || ContinueRequested || player == null) return -1;
            int nearest = -1;
            float best = 2.6f * 2.6f;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] == null || i > 0 && Choice != 0) continue;
                Vector3 delta = points[i].transform.position - player.position;
                if (Mathf.Abs(delta.y) > 2.5f) continue;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance > best) continue;
                nearest = i;
                best = distance;
            }

            return nearest;
        }
    }

    public static bool CanBegin(int chapter, int wave, bool objectiveComplete, bool tactical, bool shop, bool continuingDragon)
    {
        return chapter >= 1 && chapter <= 25 && wave >= 1 && wave < BeachRunModel.WaveCount
            && objectiveComplete && !tactical && !shop && !continuingDragon;
    }

    public bool Begin(int chapter, int wave, int restoredChoice)
    {
        if (Active || !CanBegin(chapter, wave, true, false, false, false) || restoredChoice < 0 || restoredChoice > 2) return false;
        StageId = chapter * 10 + wave;
        Choice = restoredChoice;
        Active = true;
        ContinueRequested = false;
        aftermath = BeachStoryCatalog.Aftermath(chapter, wave);
        return true;
    }

    public bool SelectSupport(int choice)
    {
        if (!Active || ContinueRequested || Choice != 0 || choice < 1 || choice > 2) return false;
        Choice = choice;
        if (labels[1] != null) labels[1].text = choice == 1 ? "海员已安全 · 医疗支持已领取" : "海员由接应小队照料";
        if (labels[2] != null) labels[2].text = choice == 2 ? "物资已回收 · 备用弹药+30" : "剩余物资留给撤离小队";
        return true;
    }

    public bool RequestContinue()
    {
        if (!Active || ContinueRequested) return false;
        ContinueRequested = true;
        return true;
    }

    public int TryInteract()
    {
        int point = NearbyPoint;
        if (point == 0 && RequestContinue()) return -1;
        return point > 0 && SelectSupport(point) ? point : 0;
    }

    public void BuildWorld(Transform owner, Transform avatar, WaterRefugeZone water, TMP_FontAsset font)
    {
        if (!Active || owner == null || avatar == null || root != null) return;
        font = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF") ?? font;
        player = avatar;
        root = new GameObject("安全探索 · 海员交接与可选支援");
        root.transform.SetParent(owner, false);
        idle = Resources.Load<AnimationClip>("BeachCrew/Idle");
        FindMarkerMaterial();
        Vector3 origin = player.position;
        NavMeshHit start;
        bool hasOrigin = NavMesh.SamplePosition(origin, out start, 3f, NavMesh.AllAreas);
        Vector3 exit = origin;
        ExitIsFallback = !hasOrigin || !TryPoint(start.position, origin, water, 0f, out exit);
        if (ExitIsFallback)
        {
            // The exit must remain usable even when a shoreline or missing NavMesh rejects every detour.
            exit = origin;
        }

        ExitPosition = exit;
        points[0] = MakePoint("交接海员 · 继续行动", exit, aftermath + "\n交接海员 · 互动继续（支援可跳过）", font);
        sailors[0] = AddModel(points[0].transform, "BeachCrew/Sailor", 1.8f);
        Vector3 point;
        if (hasOrigin && TryPoint(start.position, origin, water, 115f, out point) && Separated(point, exit))
        {
            MedicalPosition = point;
            points[1] = MakePoint("可选救援 · 医疗支持", point, "协助海员 · 恢复25%生命\n与物资支持二选一", font);
            sailors[1] = AddModel(points[1].transform, "BeachCrew/Sailor", 1.8f);
        }

        if (hasOrigin && TryPoint(start.position, origin, water, -115f, out point) && Separated(point, exit)
            && (!HasMedicalPoint || Separated(point, MedicalPosition)))
        {
            SupplyPosition = point;
            points[2] = MakePoint("可选回收 · 物资支持", point, "回收补给 · 备用弹药+30\n与医疗支持二选一", font);
            AddModel(points[2].transform, "BeachCampaign/Models/crate", 0.9f);
        }

        if (Choice != 0)
        {
            int restored = Choice;
            Choice = 0;
            SelectSupport(restored);
        }
    }

    private bool TryPoint(Vector3 start, Vector3 origin, WaterRefugeZone water, float heading, out Vector3 result)
    {
        result = origin;
        var path = new NavMeshPath();
        float facing = player.eulerAngles.y + heading;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int radius = attempt < 4 ? 6 + attempt * 2 : 4;
            for (int turn = 0; turn < 8; turn++)
            {
                float angle = (facing + (turn % 2 == 0 ? 1 : -1) * ((turn + 1) / 2) * 25f) * Mathf.Deg2Rad;
                Vector3 desired = origin + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(desired, out hit, 1.5f, NavMesh.AllAreas)) continue;
                if (water != null && !water.IsDryGround(hit.position)) continue;
                if (points[0] != null && !Separated(hit.position, ExitPosition)) continue;
                if (points[1] != null && !Separated(hit.position, MedicalPosition)) continue;
                if (Vector3.Distance(origin, hit.position) > 14f || Mathf.Abs(hit.position.y - origin.y) > 3f) continue;
                if (Physics.CheckCapsule(hit.position + Vector3.up * 0.5f, hit.position + Vector3.up * 1.5f, 0.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++)
                {
                    length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                }

                if (length > 18f) continue;
                result = hit.position;
                return true;
            }
        }

        return false;
    }

    private static bool Separated(Vector3 a, Vector3 b) => (a - b).sqrMagnitude >= 12.25f;

    private GameObject MakePoint(string title, Vector3 position, string caption, TMP_FontAsset font)
    {
        var point = new GameObject(title);
        point.transform.SetParent(root.transform, false);
        point.transform.position = position;
        var ring = point.AddComponent<LineRenderer>();
        ring.sharedMaterial = markerMaterial;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = 0.07f;
        ring.positionCount = 33;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI / 16f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * 1.2f, 0.1f, Mathf.Sin(angle) * 1.2f));
        }

        var captionObject = new GameObject("行动说明");
        captionObject.transform.SetParent(point.transform, false);
        captionObject.transform.localPosition = Vector3.up * 2.5f;
        var label = captionObject.AddComponent<TextMeshPro>();
        if (font != null) label.font = font;
        label.text = caption;
        label.fontSize = 2.3f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.78f, 1f, 0.94f);
        label.rectTransform.sizeDelta = new Vector2(12f, 3f);
        captionObject.AddComponent<BeachOperationLabel>();
        int index = points[0] == null ? 0 : title.Contains("救援") ? 1 : 2;
        labels[index] = label;
        return point;
    }

    private GameObject AddModel(Transform parent, string resource, float height)
    {
        var prefab = Resources.Load<GameObject>(resource);
        if (prefab == null) return null;
        var model = Object.Instantiate(prefab, parent);
        foreach (var collider in model.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            model.transform.localScale *= height / Mathf.Max(0.1f, bounds.size.y);
        }

        return model;
    }

    private void FindMarkerMaterial()
    {
        foreach (var beacon in Object.FindObjectsOfType<BeachObjectiveBeacon>(true))
        {
            if (beacon.gameObject.scene != player.gameObject.scene) continue;
            var line = beacon.GetComponentInChildren<LineRenderer>(true);
            if (line == null || line.sharedMaterial == null) continue;
            markerMaterial = line.sharedMaterial;
            return;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return;
        markerMaterial = new Material(shader);
        markerMaterial.color = new Color(0.24f, 0.9f, 0.8f);
        ownsMaterial = true;
    }

    public void Tick(float delta)
    {
        if (!Active || idle == null || idle.length <= 0f) return;
        animationClock += Mathf.Max(0f, delta);
        foreach (var sailor in sailors)
        {
            if (sailor == null) continue;
            idle.SampleAnimation(sailor, animationClock % idle.length);
            sailor.transform.localPosition = Vector3.zero;
        }
    }

    private int DistanceTo(Vector3 point) => Mathf.CeilToInt(Vector3.ProjectOnPlane(point - player.position, Vector3.up).magnitude);

    public void End()
    {
        Active = false;
        if (root != null)
        {
            root.SetActive(false);
            Remove(root);
        }

        if (ownsMaterial && markerMaterial != null) Remove(markerMaterial);
        root = null;
        player = null;
        markerMaterial = null;
        ownsMaterial = false;
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = null;
            labels[i] = null;
        }

        for (int i = 0; i < sailors.Length; i++)
        {
            sailors[i] = null;
        }
    }

    private static void Remove(Object target)
    {
        if (Application.isPlaying) Object.Destroy(target);
        else Object.DestroyImmediate(target);
    }
}
