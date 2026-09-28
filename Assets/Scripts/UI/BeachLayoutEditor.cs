using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class BeachLayoutEditor : MonoBehaviour
{
    [SerializeField] private BeachControlDefaults defaults;
    [SerializeField] private RectTransform previewArea;
    [SerializeField] private RectTransform[] previews;
    [SerializeField] private UnityEngine.UI.Slider sizeSlider;
    [SerializeField] private UnityEngine.UI.Button saveButton, resetButton, cancelButton;
    [SerializeField] private TextMeshProUGUI selectedLabel, statusLabel;
    private BeachProfile profile;
    private readonly List<BeachControlPose> draft = new List<BeachControlPose>();
    private int selected;
    private Vector2 lastSize;
    private bool bound;
    public void Open(BeachProfile source)
    {
        profile = source;
        if (!bound)
        {
            bound = true;
            sizeSlider.onValueChanged.AddListener(Resize);
            saveButton.onClick.AddListener(Save); resetButton.onClick.AddListener(ResetDraft);
            cancelButton.onClick.AddListener(() => gameObject.SetActive(false));
            for (int i = 0; i < previews.Length; i++)
            {
                var drag = previews[i].GetComponent<BeachControlDrag>(); drag.Owner = this; drag.Index = i;
            }
        }
        draft.Clear();
        foreach (var p in defaults.poses) draft.Add((profile.FindControl(p.id) ?? p).Copy());
        gameObject.SetActive(true); statusLabel.text = "拖动圆形按钮调整位置 · 下方滑条调整大小 · 保存后下次出击生效";
        Canvas.ForceUpdateCanvases(); Render(); Select(0);
    }
    private void LateUpdate() { if (draft.Count > 0 && lastSize != previewArea.rect.size) Render(); }
    private void Render()
    {
        lastSize = previewArea.rect.size;
        for (int i = 0; i < draft.Count; i++) BeachControlGeometry.Apply(previews[i], previewArea, draft[i], defaults.sizes[i]);
    }
    public void Select(int index)
    {
        if (index < 0 || index >= draft.Count) return;
        selected = index; sizeSlider.SetValueWithoutNotify(draft[index].scale);
        selectedLabel.text = defaults.titles[index] + "  ·  " + Mathf.RoundToInt(draft[index].scale * 100) + "%";
        for (int i = 0; i < previews.Length; i++) previews[i].GetComponent<UnityEngine.UI.Image>().color = i == index
            ? new Color32(243, 139, 118, 245) : new Color32(42, 145, 180, 215);
    }
    public void Move(int index, Vector2 screenPoint, Camera camera)
    {
        if (index < 0 || index >= draft.Count) return;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(previewArea, screenPoint, camera, out local)) return;
        Select(index); var p = draft[index];
        p.x = Mathf.Clamp01((local.x - previewArea.rect.xMin) / previewArea.rect.width);
        p.y = Mathf.Clamp01((local.y - previewArea.rect.yMin) / previewArea.rect.height);
        Render();
    }
    private void Resize(float value) { if (draft.Count == 0) return; draft[selected].scale = Mathf.Clamp(value, 0.65f, 1.6f); Render(); Select(selected); }
    private void ResetDraft() { draft.Clear(); foreach (var p in defaults.poses) draft.Add(p.Copy()); Render(); Select(0); statusLabel.text = "已恢复默认预览 · 点击保存才会应用"; }
    private void Save()
    {
        var previous = profile.controls;
        profile.controls = new List<BeachControlPose>(); foreach (var p in draft) profile.controls.Add(p.Copy());
        if (BeachProfileStore.Save(profile)) gameObject.SetActive(false);
        else { profile.controls = previous; statusLabel.text = BeachProfileStore.Status + " · 原布局仍然保留"; }
    }
}
