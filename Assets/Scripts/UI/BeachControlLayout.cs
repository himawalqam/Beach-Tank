using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Normalize centers to safe-area dimensions, not raw device pixels.
/// </summary>
public static class BeachControlGeometry
{
    public static bool CanHide(string id) => id != "JoystickBase" && id != "Fire" && id != "Run";

    private static readonly Vector2[] PreviousCenters = {
        new Vector2(0.119f, 0.2f),
        new Vector2(0.92625f, 0.16222f),
        new Vector2(0.93f, 0.34222f),
        new Vector2(0.835f, 0.25778f),
        new Vector2(0.83875f, 0.12444f),
        new Vector2(0.76875f, 0.16667f),
        new Vector2(0.0925f, 0.36889f),
        new Vector2(0.74f, 0.35f),
        new Vector2(0.825f, 0.45f),
        new Vector2(0.1f, 0.59f)
    };
    private static readonly string[] PreviousIds = { "JoystickBase", "Fire", "Aim", "Jump", "Crouch", "Reload", "Run", "Dash", "Nova", "FireLeft" };

    public static BeachControlPose Resolve(BeachProfile profile, BeachControlDefaults defaults, int index, RectTransform safe)
    {
        var authored = defaults.poses[index];
        var saved = profile.FindControl(authored.id);
        // A previously saved untouched default gets the new arc. Genuine custom placements stay intact.
        int previous = Array.IndexOf(PreviousIds, authored.id);
        bool previousDefault = saved != null && previous >= 0 && Mathf.Abs(saved.scale - 1f) < 0.001f && (new Vector2(saved.x, saved.y) - PreviousCenters[previous]).sqrMagnitude < 0.000001f;
        if (saved != null && !previousDefault) return saved.Copy();
        var pose = DefaultPose(authored, safe);
        if (saved != null)
        {
            pose.hidden = saved.hidden;
        }

        return pose;
    }

    public static BeachControlPose DefaultPose(BeachControlPose authored, RectTransform safe)
    {
        var pose = authored.Copy();
        // Keep the thumb arcs close to the edges on long phones.
        pose.x = pose.id == "JoystickBase" || pose.id == "FireLeft" ? pose.x * 1600f / Mathf.Max(1f, safe.rect.width) : 1f - (1f - pose.x) * 1600f / Mathf.Max(1f, safe.rect.width);
        pose.y *= 900f / Mathf.Max(1f, safe.rect.height);
        if (pose.id == "Reload" && safe.rect.width < 1440f)
        {
            pose.x = 1f - 490f / Mathf.Max(1f, safe.rect.width);
            pose.y = 344f / Mathf.Max(1f, safe.rect.height);
        }

        return pose;
    }

    public static void Apply(RectTransform item, RectTransform safe, BeachControlPose pose, float size) => Apply(item, safe, pose, Vector2.one * size, Vector3.one);

    public static void Apply(RectTransform item, RectTransform safe, BeachControlPose pose, Vector2 size, Vector3 scale)
    {
        // Preserve the authored scale: labels, borders and icons must shrink with the button.
        item.localScale = scale;
        var motion = item.GetComponent<BeachButtonMotion>();
        if (motion != null)
        {
            motion.SetBaseScale(scale);
        }

        item.sizeDelta = new Vector2(Mathf.Max(1f, size.x * pose.scale), Mathf.Max(1f, size.y * pose.scale));
        Vector2 half = new Vector2(
            item.sizeDelta.x * scale.x * 0.5f / Mathf.Max(1, safe.rect.width),
            item.sizeDelta.y * scale.y * 0.5f / Mathf.Max(1, safe.rect.height)
        );
        pose.x = Mathf.Clamp(pose.x, half.x, 1f - half.x);
        pose.y = Mathf.Clamp(pose.y, half.y, 1f - half.y);
        Vector3 point = safe.TransformPoint(new Vector3(safe.rect.xMin + safe.rect.width * pose.x, safe.rect.yMin + safe.rect.height * pose.y));
        var parent = item.parent as RectTransform;
        Vector3 local = parent.InverseTransformPoint(point);
        item.anchorMin = item.anchorMax = new Vector2(
            (local.x - parent.rect.xMin) / Mathf.Max(1f, parent.rect.width),
            (local.y - parent.rect.yMin) / Mathf.Max(1f, parent.rect.height)
        );
        item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = Vector2.zero;
    }
}

public sealed class BeachControlLayout : MonoBehaviour
{
    [SerializeField]
    private RectTransform safeArea;
    [SerializeField]
    private BeachControlDefaults defaults;
    [SerializeField]
    private RectTransform[] targets;
    [SerializeField]
    private BeachTouchControl moveControl;
    private BeachProfile profile;
    private Vector2 lastSize;

    private void Start()
    {
        if (profile == null)
        {
            profile = BeachProfileStore.Load();
        }

        Apply();
    }

    public void ApplyProfile(BeachProfile settings)
    {
        profile = settings;
        Apply();
    }

    private void OnEnable()
    {
        if (profile != null)
        {
            Apply();
        }
    }

    private void LateUpdate()
    {
        if (profile != null && safeArea.rect.size != lastSize)
        {
            Apply();
        }
    }

    public void Apply()
    {
        if (defaults == null || safeArea == null || profile == null) return;
        Canvas.ForceUpdateCanvases();
        lastSize = safeArea.rect.size;
        // The CanvasScaler already scales reference units to the device; applying it twice shrinks touch controls.
        for (int i = 0; i < targets.Length && i < defaults.poses.Length; i++)
        {
            if (targets[i] == null) continue;
            var pose = BeachControlGeometry.Resolve(profile, defaults, i, safeArea);
            targets[i].gameObject.SetActive(pose.id != "Run" && (!BeachControlGeometry.CanHide(pose.id) || !pose.hidden) && (pose.id != "FireLeft" || profile.dualFire));
            if (i == 0 && moveControl != null)
            {
                // Move the joystick's actual touch region with its visible button, not just its decoration.
                var area = (RectTransform)moveControl.transform;
                area.anchorMin = area.anchorMax = new Vector2(pose.x, pose.y);
                area.pivot = new Vector2(0.5f, 0.5f);
                area.anchoredPosition = Vector2.zero;
                var visibleSize = Vector2.Scale(defaults.SizeAt(i), (Vector2)defaults.ScaleAt(i)) * pose.scale;
                area.sizeDelta = new Vector2(Mathf.Max(420f, visibleSize.x * 1.8f), Mathf.Max(420f, visibleSize.y * 1.8f));
            }

            BeachControlGeometry.Apply(targets[i], safeArea, pose.Copy(), defaults.SizeAt(i), defaults.ScaleAt(i));
        }

        if (moveControl != null)
        {
            moveControl.RefreshStickHome();
        }
    }
}
