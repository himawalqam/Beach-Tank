using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Normalize centers to safe-area dimensions, not raw device pixels.</summary>
public static class BeachControlGeometry
{
    public static void Apply(RectTransform item, RectTransform safe, BeachControlPose pose, float size)
    {
        item.localScale = Vector3.one * pose.scale;
        item.sizeDelta = new Vector2(size, size);
        Vector2 half = new Vector2(size * pose.scale * 0.5f / Mathf.Max(1, safe.rect.width), size * pose.scale * 0.5f / Mathf.Max(1, safe.rect.height));
        pose.x = Mathf.Clamp(pose.x, half.x, 1f - half.x); pose.y = Mathf.Clamp(pose.y, half.y, 1f - half.y);
        Vector3 point = safe.TransformPoint(new Vector3(safe.rect.xMin + safe.rect.width * pose.x, safe.rect.yMin + safe.rect.height * pose.y));
        var parent = item.parent as RectTransform;
        Vector3 local = parent.InverseTransformPoint(point);
        item.anchorMin = item.anchorMax = new Vector2((local.x - parent.rect.xMin) / Mathf.Max(1f, parent.rect.width), (local.y - parent.rect.yMin) / Mathf.Max(1f, parent.rect.height));
        item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = Vector2.zero;
    }
}

public sealed class BeachControlLayout : MonoBehaviour
{
    [SerializeField] private RectTransform safeArea;
    [SerializeField] private BeachControlDefaults defaults;
    [SerializeField] private RectTransform[] targets;
    [SerializeField] private BeachTouchControl moveControl;
    private BeachProfile profile;
    private Vector2 lastSize;
    private void Start() { profile = BeachProfileStore.Load(); Apply(); }
    private void OnEnable() { if (profile != null) Apply(); }
    private void LateUpdate() { if (profile != null && safeArea.rect.size != lastSize) Apply(); }
    public void Apply()
    {
        if (defaults == null || safeArea == null || profile == null) return;
        Canvas.ForceUpdateCanvases(); lastSize = safeArea.rect.size;
        for (int i = 0; i < targets.Length && i < defaults.poses.Length; i++)
        {
            if (targets[i] == null) continue;
            var pose = profile.FindControl(defaults.poses[i].id) ?? defaults.poses[i].Copy();
            if (i == 0 && moveControl != null)
            {
                // Move the joystick's actual touch region with its visible button, not just its decoration.
                var area = (RectTransform)moveControl.transform;
                area.anchorMin = area.anchorMax = new Vector2(pose.x, pose.y);
                area.pivot = new Vector2(0.5f, 0.5f); area.anchoredPosition = Vector2.zero;
                area.sizeDelta = Vector2.one * Mathf.Max(280f, defaults.sizes[i] * pose.scale * 1.8f);
            }
            BeachControlGeometry.Apply(targets[i], safeArea, pose.Copy(), defaults.sizes[i]);
        }
        if (moveControl != null) moveControl.RefreshStickHome();
    }
}
