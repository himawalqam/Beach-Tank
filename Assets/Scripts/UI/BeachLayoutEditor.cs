using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class BeachLayoutEditor : MonoBehaviour
{
    [SerializeField]
    private BeachControlDefaults defaults;
    [SerializeField]
    private RectTransform previewArea;
    [SerializeField]
    private RectTransform[] previews;
    [SerializeField]
    private UnityEngine.UI.Slider sizeSlider;
    [SerializeField]
    private UnityEngine.UI.Button saveButton;
    [SerializeField]
    private UnityEngine.UI.Button resetButton;
    [SerializeField]
    private UnityEngine.UI.Button cancelButton;
    [SerializeField]
    private TextMeshProUGUI selectedLabel;
    [SerializeField]
    private TextMeshProUGUI statusLabel;
    [SerializeField]
    private UnityEngine.UI.Slider mouseSlider;
    [SerializeField]
    private UnityEngine.UI.Slider touchSlider;
    [SerializeField]
    private UnityEngine.UI.Slider aimSlider;
    [SerializeField]
    private TextMeshProUGUI sensitivityLabel;
    [SerializeField]
    private UnityEngine.UI.Button closeButton;
    [SerializeField]
    private UnityEngine.UI.Toggle dualFireToggle;
    [SerializeField]
    private UnityEngine.UI.Toggle visibleToggle;
    [SerializeField]
    private UnityEngine.UI.Button layoutTab;
    [SerializeField]
    private UnityEngine.UI.Button preferencesTab;
    [SerializeField]
    private GameObject preferencesPane;
    [SerializeField]
    private BeachAudio soundscape;
    [SerializeField]
    private UnityEngine.UI.Slider musicSlider;
    [SerializeField]
    private UnityEngine.UI.Slider effectsSlider;
    [SerializeField]
    private TextMeshProUGUI musicLabel;
    [SerializeField]
    private TextMeshProUGUI effectsLabel;
    [SerializeField]
    private UnityEngine.UI.Button[] frameRateButtons;
    [SerializeField]
    private TextMeshProUGUI frameRateHint;
    [SerializeField]
    private bool preserveToolbarLayout;
    [SerializeField]
    private Vector2 toolbarLayoutPosition;
    private System.Action<BeachProfile> applied;

    public bool IsOpen => gameObject.activeSelf;

    private BeachProfile profile;
    private readonly List<BeachControlPose> draft = new List<BeachControlPose>();
    private int selected;
    private int draftFrameRate = 60;
    private Vector2 lastSize;
    private bool bound;

    private struct HiddenLayer
    {
        public CanvasGroup group;
        public float alpha;
        public bool interactable;
        public bool raycasts;
        public bool added;
    }

    private readonly List<HiddenLayer> hiddenLayers = new List<HiddenLayer>();

    public void Open(BeachProfile source, System.Action<BeachProfile> onApplied = null)
    {
        profile = source;
        applied = onApplied;
        var presentation = GetComponent<BeachSettingsPresentation>();
        if (presentation == null)
        {
            presentation = gameObject.AddComponent<BeachSettingsPresentation>();
        }
        presentation.Apply(Application.platform == RuntimePlatform.Android);
        if (!bound)
        {
            bound = true;
            sizeSlider.onValueChanged.AddListener(Resize);
            saveButton.onClick.AddListener(Save);
            resetButton.onClick.AddListener(ResetDraft);
            cancelButton.onClick.AddListener(Close);
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }

            if (layoutTab != null)
            {
                layoutTab.onClick.AddListener(() => ShowPreferences(false));
            }

            if (preferencesTab != null)
            {
                preferencesTab.onClick.AddListener(() => ShowPreferences(true));
            }

            if (dualFireToggle != null)
            {
                dualFireToggle.onValueChanged.AddListener(_ => Render());
            }

            if (visibleToggle != null)
            {
                visibleToggle.onValueChanged.AddListener(SetSelectedVisible);
            }

            if (frameRateButtons != null)
            {
                for (int i = 0; i < frameRateButtons.Length; i++)
                {
                    int rate = 60 + i * 30;
                    if (frameRateButtons[i] != null)
                    {
                        frameRateButtons[i].onClick.AddListener(() => SelectFrameRate(rate));
                    }
                }
            }

            foreach (var slider in new[] { mouseSlider, touchSlider, aimSlider })
            {
                if (slider != null)
                {
                    slider.onValueChanged.AddListener(_ => RenderSensitivity());
                }
            }

            foreach (var slider in new[] { musicSlider, effectsSlider })
            {
                if (slider != null)
                {
                    slider.onValueChanged.AddListener(_ => PreviewAudio());
                }
            }

            for (int i = 0; i < previews.Length; i++)
            {
                var drag = previews[i].GetComponent<BeachControlDrag>();
                drag.Owner = this;
                drag.Index = i;
            }
        }

        draft.Clear();
        for (int i = 0; i < defaults.poses.Length; i++)
        {
            draft.Add(BeachControlGeometry.Resolve(profile, defaults, i, previewArea));
        }

        SetSensitivity(profile.mouseSensitivity, profile.touchSensitivity, profile.aimSensitivity);
        SetAudio(profile.musicVolume, profile.effectsVolume);
        SelectFrameRate(profile.targetFrameRate);
        if (dualFireToggle != null)
        {
            dualFireToggle.SetIsOnWithoutNotify(profile.dualFire);
        }

        ShowPreferences(false);
        BeachUITransition.Set(gameObject, true);
        TakeFocus();
        statusLabel.text = "拖动按键 · 淡色按键可重新显示";
        Canvas.ForceUpdateCanvases();
        Render();
        Select(0);
    }

    public void Close()
    {
        if (soundscape != null)
        {
            soundscape.ApplySettings(profile);
        }

        BeachUITransition.Set(gameObject, false);
        ReleaseFocus();
    }

    public void ShowPreferences(bool value)
    {
        var toolbar = transform.Find("Toolbar") as RectTransform;
        if (toolbar != null)
        {
            if (preserveToolbarLayout)
            {
                toolbar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(1120f, previewArea.rect.width * 0.88f));
                float footerY = Mathf.Max(
                    previewArea.rect.height * -0.38f,
                    previewArea.rect.yMin + toolbar.rect.height * toolbar.localScale.y * 0.77f + 24f
                );
                toolbar.anchoredPosition = new Vector2(0f, value ? footerY : toolbarLayoutPosition.y);
            }
            else
            {
                toolbar.anchorMin = toolbar.anchorMax = new Vector2(0.5f, 0.5f);
                toolbar.sizeDelta = new Vector2(Mathf.Min(760f, previewArea.rect.width * 0.58f), value ? 106f : 240f);
                toolbar.anchoredPosition = new Vector2(value ? 0 : -100f, previewArea.rect.height * (value ? -0.38f : 0.29f));
                float bottom = value ? 0.06f : 0.045f;
                float top = value ? 0.94f : 0.415f;
                BeachUILayout.Region((RectTransform)resetButton.transform, new Vector2(0.025f, bottom), new Vector2(0.315f, top));
                BeachUILayout.Region((RectTransform)saveButton.transform, new Vector2(0.35f, bottom), new Vector2(0.65f, top));
                BeachUILayout.Region((RectTransform)cancelButton.transform, new Vector2(0.685f, bottom), new Vector2(0.975f, top));
            }
        }

        if (preferencesPane != null)
        {
            BeachUITransition.Set(preferencesPane, value);
        }

        BeachUITransition.Set(previewArea.gameObject, !value);
        if (sizeSlider != null)
        {
            sizeSlider.gameObject.SetActive(!value);
        }

        if (selectedLabel != null)
        {
            selectedLabel.gameObject.SetActive(!value);
        }

        if (visibleToggle != null)
        {
            visibleToggle.gameObject.SetActive(!value);
        }

        if (statusLabel != null)
        {
            statusLabel.color = BeachShopPresentation.Paper;
            statusLabel.text = value ? "保存后生效" : "拖动按键 · 淡色按键可重新显示";
        }
    }

    private void LateUpdate()
    {
        foreach (var layer in hiddenLayers)
        {
            if (layer.group != null)
            {
                layer.group.alpha = 0;
                layer.group.interactable = false;
                layer.group.blocksRaycasts = false;
            }
        }

        if (draft.Count > 0 && lastSize != previewArea.rect.size)
        {
            Render();
            var toolbar = transform.Find("Toolbar") as RectTransform;
            if (preserveToolbarLayout && toolbar != null)
            {
                toolbar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(1120f, previewArea.rect.width * 0.88f));
            }
        }
    }

    private void TakeFocus()
    {
        if (hiddenLayers.Count > 0) return;
        var parentCanvas = GetComponentInParent<Canvas>();
        var root = parentCanvas != null ? parentCanvas.rootCanvas : null;
        var canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = gameObject.AddComponent<Canvas>();
        }

        canvas.overrideSorting = true;
        canvas.sortingLayerID = root != null ? root.sortingLayerID : 0;
        canvas.sortingOrder = (root != null ? root.sortingOrder : 0) + 100;
        if (GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        }

        var shade = GetComponent<UnityEngine.UI.Image>();
        if (shade == null)
        {
            shade = gameObject.AddComponent<UnityEngine.UI.Image>();
        }

        shade.color = new Color(0.035f, 0.10f, 0.14f, 0.97f);
        shade.raycastTarget = true;
        transform.SetAsLastSibling();
        if (transform.parent != null)
        {
            foreach (Transform sibling in transform.parent)
            {
                if (sibling == transform || !sibling.gameObject.activeSelf) continue;
                var group = sibling.GetComponent<CanvasGroup>();
                bool added = group == null;
                if (added)
                {
                    group = sibling.gameObject.AddComponent<CanvasGroup>();
                }

                hiddenLayers.Add(new HiddenLayer { group = group, alpha = group.alpha, interactable = group.interactable, raycasts = group.blocksRaycasts, added = added });
                group.alpha = 0;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void ReleaseFocus()
    {
        foreach (var layer in hiddenLayers)
        {
            if (layer.group != null)
            {
                layer.group.alpha = layer.alpha;
                layer.group.interactable = layer.interactable;
                layer.group.blocksRaycasts = layer.raycasts;
                if (layer.added)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(layer.group);
                    }
                    else
                    {
                        DestroyImmediate(layer.group);
                    }
                }
            }
        }

        hiddenLayers.Clear();
    }

    private void Render()
    {
        lastSize = previewArea.rect.size;
        for (int i = 0; i < draft.Count && i < previews.Length; i++)
        {
            BeachControlGeometry.Apply(previews[i], previewArea, draft[i], defaults.SizeAt(i), defaults.ScaleAt(i));
            // Keep hidden controls selectable so they can always be restored.
            previews[i].gameObject.SetActive(draft[i].id != "Run");
            var group = previews[i].GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = draft[i].hidden || draft[i].id == "FireLeft" && (dualFireToggle == null || !dualFireToggle.isOn) ? 0.35f : 1f;
            }
        }
    }

    public void Select(int index)
    {
        if (index < 0 || index >= draft.Count || defaults.poses[index].id == "Run") return;
        selected = index;
        sizeSlider.SetValueWithoutNotify(draft[index].scale);
        selectedLabel.text = defaults.titles[index] + "  ·  " + Mathf.RoundToInt(draft[index].scale * 100) + "%";
        if (visibleToggle != null)
        {
            visibleToggle.interactable = BeachControlGeometry.CanHide(draft[index].id);
            visibleToggle.SetIsOnWithoutNotify(!draft[index].hidden && (draft[index].id != "FireLeft" || dualFireToggle != null && dualFireToggle.isOn));
        }

        for (int i = 0; i < previews.Length; i++)
        {
            previews[i].GetComponent<UnityEngine.UI.Image>().color = i == index ? new Color32(243, 139, 118, 245) : new Color32(42, 145, 180, 215);
        }
    }

    private void SetSelectedVisible(bool value)
    {
        if (selected >= draft.Count || !BeachControlGeometry.CanHide(draft[selected].id)) return;
        draft[selected].hidden = !value;
        if (value && draft[selected].id == "FireLeft" && dualFireToggle != null)
        {
            dualFireToggle.SetIsOnWithoutNotify(true);
        }

        Render();
        Select(selected);
    }

    public void Move(int index, Vector2 screenPoint, Camera camera)
    {
        if (index < 0 || index >= draft.Count || defaults.poses[index].id == "Run") return;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(previewArea, screenPoint, camera, out local)) return;
        Select(index);
        var p = draft[index];
        p.x = Mathf.Clamp01((local.x - previewArea.rect.xMin) / previewArea.rect.width);
        p.y = Mathf.Clamp01((local.y - previewArea.rect.yMin) / previewArea.rect.height);
        Render();
    }

    private void Resize(float value)
    {
        if (draft.Count == 0) return;
        draft[selected].scale = Mathf.Clamp(value, 0.65f, 1.6f);
        Render();
        Select(selected);
    }

    private void ResetDraft()
    {
        draft.Clear();
        foreach (var p in defaults.poses)
        {
            draft.Add(BeachControlGeometry.DefaultPose(p, previewArea));
        }

        SetSensitivity(1f, 1f, 0.75f);
        SetAudio(0.55f, 0.8f);
        SelectFrameRate(60);
        if (dualFireToggle != null)
        {
            dualFireToggle.SetIsOnWithoutNotify(false);
        }

        Render();
        Select(0);
        statusLabel.text = "已恢复默认预览 · 点击保存才会应用";
    }

    private void SelectFrameRate(int value)
    {
        draftFrameRate = BeachPerformance.ValidFrameRate(value) ? value : 60;
        if (frameRateButtons != null)
        {
            for (int i = 0; i < frameRateButtons.Length; i++)
            {
                var button = frameRateButtons[i];
                if (button == null) continue;
                bool chosen = draftFrameRate == 60 + i * 30;
                var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null)
                {
                    label.text = (chosen ? "✓ " : "") + (60 + i * 30) + " FPS";
                    label.color = chosen ? BeachBreezeSkin.Ink : BeachShopPresentation.Paper;
                }

                var colors = button.colors;
                colors.normalColor = Color.white;
                button.colors = colors;
                var image = button.GetComponent<UnityEngine.UI.Image>();
                if (image != null)
                {
                    image.color = chosen ? new Color32(214, 181, 124, 255) : BeachShopPresentation.Sea;
                }
            }
        }

        if (frameRateHint != null)
        {
            frameRateHint.text = BeachPerformance.Description(draftFrameRate) + " · 保存后生效\n高帧率需屏幕支持，实际帧率随设备负载变化";
        }
    }

    private void SetSensitivity(float mouse, float touch, float aim)
    {
        if (mouseSlider != null)
        {
            mouseSlider.SetValueWithoutNotify(mouse);
        }

        if (touchSlider != null)
        {
            touchSlider.SetValueWithoutNotify(touch);
        }

        if (aimSlider != null)
        {
            aimSlider.SetValueWithoutNotify(aim);
        }

        RenderSensitivity();
    }

    private void RenderSensitivity()
    {
        if (sensitivityLabel != null)
        {
            bool android = mouseSlider != null && !mouseSlider.gameObject.activeSelf;
            sensitivityLabel.text = (android ? "" : "鼠标 " + Mathf.RoundToInt(mouseSlider.value * 100) + "%  ·  ")
                + "屏幕滑动 " + Mathf.RoundToInt(touchSlider.value * 100) + "%  ·  瞄准 " + Mathf.RoundToInt(aimSlider.value * 100) + "%";
            GetComponent<BeachSettingsPresentation>()?.RefreshValues();
        }
    }

    private void Save()
    {
        float oldMusic = profile.musicVolume;
        float oldEffects = profile.effectsVolume;
        var previous = profile.controls;
        float oldMouse = profile.mouseSensitivity;
        float oldTouch = profile.touchSensitivity;
        float oldAim = profile.aimSensitivity;
        bool oldInvert = profile.invertLookY;
        bool oldDualFire = profile.dualFire;
        int oldFrameRate = profile.targetFrameRate;
        profile.controls = new List<BeachControlPose>();
        foreach (var p in draft)
        {
            profile.controls.Add(p.Copy());
        }

        if (mouseSlider != null)
        {
            profile.mouseSensitivity = mouseSlider.value;
        }

        if (touchSlider != null)
        {
            profile.touchSensitivity = touchSlider.value;
        }

        if (aimSlider != null)
        {
            profile.aimSensitivity = aimSlider.value;
        }

        profile.invertLookY = false;

        if (dualFireToggle != null)
        {
            profile.dualFire = dualFireToggle.isOn;
        }

        if (musicSlider != null)
        {
            profile.musicVolume = musicSlider.value;
        }

        if (effectsSlider != null)
        {
            profile.effectsVolume = effectsSlider.value;
        }

        profile.targetFrameRate = draftFrameRate;
        if (BeachProfileStore.Save(profile))
        {
            BeachPerformance.ApplySettings(profile);
            applied?.Invoke(profile);
            Close();
        }
        else
        {
            profile.controls = previous;
            profile.mouseSensitivity = oldMouse;
            profile.touchSensitivity = oldTouch;
            profile.aimSensitivity = oldAim;
            profile.invertLookY = oldInvert;
            profile.dualFire = oldDualFire;
            profile.musicVolume = oldMusic;
            profile.effectsVolume = oldEffects;
            profile.targetFrameRate = oldFrameRate;
            if (soundscape != null)
            {
                soundscape.ApplySettings(profile);
            }

            statusLabel.text = BeachProfileStore.Status + " · 原设置仍然保留";
        }
    }

    private void SetAudio(float background, float effects)
    {
        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(background);
        }

        if (effectsSlider != null)
        {
            effectsSlider.SetValueWithoutNotify(effects);
        }

        PreviewAudio();
    }

    private void PreviewAudio()
    {
        if (musicSlider == null || effectsSlider == null) return;
        if (musicLabel != null)
        {
            musicLabel.text = "音乐 " + Mathf.RoundToInt(musicSlider.value * 100) + "%";
        }

        if (effectsLabel != null)
        {
            effectsLabel.text = "音效 " + Mathf.RoundToInt(effectsSlider.value * 100) + "%";
        }

        if (soundscape != null)
        {
            soundscape.SetVolumes(musicSlider.value, effectsSlider.value);
        }
    }

    private void OnDisable()
    {
        ReleaseFocus();
        if (soundscape != null)
        {
            soundscape.ApplySettings(profile);
        }
    }
}
