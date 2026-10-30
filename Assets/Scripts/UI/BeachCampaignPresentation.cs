using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared campaign copy and progress on the existing lobby and battle canvases.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachCampaignPresentation : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI goalTitle;
    [SerializeField] private TextMeshProUGUI actHint;
    [SerializeField] private TextMeshProUGUI[] hubChips;
    [SerializeField] private GameObject dialog;
    [SerializeField] private TextMeshProUGUI dialogTitle;
    [SerializeField] private TextMeshProUGUI dialogDetail;
    [SerializeField] private Button acceptButton;
    [SerializeField] private Button backButton;

    [SerializeField] private TextMeshProUGUI memoryLabel;
    [SerializeField] private TextMeshProUGUI stageToast;
    [SerializeField] private GameObject memoryBackdrop;
    [SerializeField] private GameObject stageBackdrop;
    [SerializeField] private TextMeshProUGUI pauseDetail;
    [SerializeField] private TextMeshProUGUI[] pauseChips;
    [SerializeField] private TextMeshProUGUI upgradeMemory;
    [SerializeField] private TextMeshProUGUI resultSummary;
    [SerializeField] private GameObject finale;
    [SerializeField] private TextMeshProUGUI[] finaleChips;
    [SerializeField] private Sprite[] progressFrames;

    private static readonly string[] ChipNames = { "航路", "居民", "岛心" };
    private static readonly string[] ChipStates = { "待完成", "进行中", "已完成" };
    private BeachProfile profile;
    private Action sortie;
    private bool intro;
    private bool bound;
    private int stageChapter = -1;
    private int stageWave = -1;
    private float memoryUntil;
    private float toastUntil;
    private bool stageHintsActive;
    private static TMP_FontAsset storyFont;

    public bool IsOpen => dialog != null && dialog.activeSelf;

    public void InitializeHub(BeachProfile currentProfile, bool showIntro)
    {
        profile = currentProfile;
        if (!bound && acceptButton != null && backButton != null)
        {
            acceptButton.onClick.AddListener(ConfirmDialog);
            backButton.onClick.AddListener(CloseBriefing);
            bound = true;
        }

        if (dialog != null)
        {
            BeachUITransition.Set(dialog, false, true);
        }

        if (showIntro && profile != null && !profile.campaignIntroSeen)
        {
            ShowIntro();
        }
    }

    public void RefreshHub(BeachProfile currentProfile, BeachProgress progress)
    {
        int cleared = BeachCampaignCatalog.HighestCleared(currentProfile, progress);
        if (goalTitle != null)
        {
            goalTitle.text = "战役目标\n<size=80%>" + BeachCampaignCatalog.Goal + "</size>";
        }

        if (actHint != null)
        {
            actHint.text = BeachStoryCatalog.HubStatus(cleared);
            UseStoryFont(actHint);
        }

        RefreshChips(hubChips, cleared);
    }

    public void ShowIntro()
    {
        if (dialog == null || profile == null) return;
        intro = true;
        sortie = null;
        dialogTitle.text = "海岸小队 · 行动简报";
        dialogDetail.text = BeachCampaignCatalog.Introduction;
        UseStoryFont(dialogDetail);
        acceptButton.GetComponentInChildren<TextMeshProUGUI>().text = "开始行动";
        backButton.gameObject.SetActive(false);
        OpenDialog();
    }

    public void ShowBriefing(int chapter, Action confirmed)
    {
        if (dialog == null || IsOpen) return;
        intro = false;
        sortie = confirmed;
        dialogTitle.text = "第 " + chapter + " 章 · " + BeachChapterCatalog.Get(chapter).Title;
        dialogDetail.text = BeachCampaignCatalog.Briefing(chapter);
        UseStoryFont(dialogDetail);
        acceptButton.GetComponentInChildren<TextMeshProUGUI>().text = "出击";
        backButton.GetComponentInChildren<TextMeshProUGUI>().text = "返回";
        backButton.gameObject.SetActive(true);
        OpenDialog();
    }

    private void OpenDialog()
    {
        dialog.transform.SetAsLastSibling();
        BeachUITransition.Set(dialog, true, true);
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void ConfirmDialog()
    {
        if (!IsOpen) return;
        if (intro)
        {
            profile.campaignIntroSeen = true;
            if (!BeachProfileStore.Save(profile))
            {
                // Keep this session usable; the next load may repeat the intro if storage is unavailable.
                Debug.LogWarning("战役说明标记未保存：" + BeachProfileStore.Status);
            }
        }

        var confirmed = sortie;
        sortie = null;
        BeachUITransition.Set(dialog, false, true);
        confirmed?.Invoke();
    }

    public void CloseBriefing()
    {
        if (!IsOpen || intro) return;
        sortie = null;
        BeachUITransition.Set(dialog, false, true);
    }

    public void ShowRun(BeachRunModel run, int cleared, bool chapterSupportGranted = false)
    {
        bool campaign = !run.IsTacticalPrototype && !run.IsShopTrial;
        var definition = BeachChapterCatalog.Get(run.Chapter);
        if (pauseDetail != null)
        {
            var title = pauseDetail.transform.parent.Find("Title")?.GetComponent<TextMeshProUGUI>();
            if (title != null)
            {
                title.text = "行动暂停";
            }

            pauseDetail.text = campaign ? "第 " + run.Chapter + " 章 · " + definition.Title + " · 阶段 " + run.Wave
                + "/3\n" + BeachCampaignCatalog.ActForChapter(run.Chapter).Tag + "\n" + definition.Memory : "";
        }

        RefreshChips(pauseChips, cleared);
        SetChipParents(pauseChips, campaign && run.Phase != BeachRunPhase.Paused);
        if (upgradeMemory != null)
        {
            upgradeMemory.text = campaign ? BeachStoryCatalog.Aftermath(run.Chapter, run.Wave) : "";
            UseStoryFont(upgradeMemory);
        }

        bool victory = run.Phase == BeachRunPhase.Victory;
        if (resultSummary != null)
        {
            resultSummary.text = !campaign ? "" : victory
                ? BeachStoryCatalog.Resolution(run.Chapter)
                : "接应仍在等待。\n行动线索：" + definition.Memory;
            if (campaign && victory && chapterSupportGranted)
            {
                resultSummary.text += "\n章节首通 +1 海晶";
            }

            UseStoryFont(resultSummary);
        }

        if (finale != null)
        {
            finale.SetActive(campaign && victory && run.Chapter == 25);
            if (finale.activeSelf)
            {
                RefreshChips(finaleChips, 25, false);
            }
        }

        if (!campaign || run.Phase != BeachRunPhase.Combat)
        {
            HideStageHints();
        }

        if (run.Phase == BeachRunPhase.Menu || run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat)
        {
            stageChapter = -1;
            stageWave = -1;
        }
    }

    public void ShowPauseObjective(BeachRunModel run, BeachMissionPrompt prompt, string help, string context)
    {
        if (pauseDetail == null || string.IsNullOrEmpty(prompt.Action)) return;
        SetChipParents(pauseChips, false);
        pauseDetail.font = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        pauseDetail.fontSize = pauseDetail.fontSizeMax = 27f;
        pauseDetail.fontSizeMin = 23f;
        pauseDetail.enableAutoSizing = true;
        pauseDetail.enableWordWrapping = true;
        pauseDetail.overflowMode = TextOverflowModes.Ellipsis;
        pauseDetail.alignment = TextAlignmentOptions.TopLeft;
        pauseDetail.lineSpacing = 6f;
        pauseDetail.margin = Vector4.zero;
        pauseDetail.color = BeachBreezeSkin.Ink;
        string stage = BeachChapterCatalog.Get(run.Chapter).StageTitle(run.Wave);
        pauseDetail.text = "<size=124%><b>" + prompt.Action + "</b></size>\n<size=90%>" + prompt.Progress
            + "</size>\n\n" + help + "\n\n<size=90%><b>" + (string.IsNullOrEmpty(context) ? stage : context) + "</b></size>";
        BeachUILayout.Region(pauseDetail.rectTransform, new Vector2(0.08f, 0.38f), new Vector2(0.92f, 0.82f));
        var title = pauseDetail.transform.parent.Find("Title")?.GetComponent<TextMeshProUGUI>();
        if (title != null)
        {
            title.text = "行动暂停 · 第 " + run.Chapter + " 章 · " + run.Wave + "/3";
        }
    }

    public void BeginStage(BeachRunModel run)
    {
        if (run.Phase != BeachRunPhase.Combat || run.IsTacticalPrototype || run.IsShopTrial)
        {
            HideStageHints();
            return;
        }

        if (stageChapter == run.Chapter && stageWave == run.Wave) return;
        stageChapter = run.Chapter;
        stageWave = run.Wave;
        HideStageHints();
        stageHintsActive = true;
        var label = memoryLabel != null ? memoryLabel : stageToast;
        if (label == null) return;
        label.text = BeachStoryCatalog.StageLine(run.Chapter, run.Wave);
        UseStoryFont(label);
        label.raycastTarget = false;
        label.gameObject.SetActive(true);
        memoryUntil = Time.unscaledTime + 6f;
        if (memoryLabel != null)
        {
            if (memoryBackdrop != null) memoryBackdrop.SetActive(true);
        }
        else
        {
            if (stageBackdrop != null) stageBackdrop.SetActive(true);
            toastUntil = memoryUntil;
        }
    }

    private void Update()
    {
        if (!stageHintsActive) return;
        if (memoryLabel != null && memoryLabel.gameObject.activeSelf && Time.unscaledTime >= memoryUntil)
        {
            memoryLabel.gameObject.SetActive(false);
            if (memoryBackdrop != null) memoryBackdrop.SetActive(false);
        }

        if (stageToast != null && stageToast.gameObject.activeSelf && Time.unscaledTime >= toastUntil)
        {
            stageToast.gameObject.SetActive(false);
            if (stageBackdrop != null) stageBackdrop.SetActive(false);
        }
    }

    private static void UseStoryFont(TextMeshProUGUI label)
    {
        if (storyFont == null) storyFont = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        if (storyFont != null) label.font = storyFont;
    }

    private void HideStageHints()
    {
        stageHintsActive = false;
        if (memoryLabel != null) memoryLabel.gameObject.SetActive(false);
        if (stageToast != null) stageToast.gameObject.SetActive(false);
        if (memoryBackdrop != null) memoryBackdrop.SetActive(false);
        if (stageBackdrop != null) stageBackdrop.SetActive(false);
    }

    private static void SetChipParents(TextMeshProUGUI[] chips, bool visible)
    {
        if (chips == null) return;
        foreach (var chip in chips)
        {
            if (chip != null) chip.transform.parent.gameObject.SetActive(visible);
        }
    }

    private void RefreshChips(TextMeshProUGUI[] chips, int cleared, bool stacked = true)
    {
        if (chips == null) return;
        for (int i = 0; i < chips.Length && i < ChipNames.Length; i++)
        {
            if (chips[i] == null) continue;
            int state = BeachCampaignCatalog.ChipState(i, cleared);
            chips[i].text = stacked ? "<b>" + ChipNames[i] + "</b>\n<size=72%>" + ChipStates[state] + "</size>"
                : ChipNames[i] + " · " + ChipStates[state];
            chips[i].color = state == 2 || chips == hubChips && state == 0 ? BeachBreezeSkin.Text : BeachBreezeSkin.Ink;
            var background = chips[i].transform.parent.GetComponent<Image>();
            if (background != null)
            {
                if (progressFrames != null && state < progressFrames.Length && progressFrames[state] != null)
                {
                    background.sprite = progressFrames[state];
                }

                background.color = Color.white;
            }
        }
    }

    private void OnDisable()
    {
        sortie = null;
    }

    private void OnDestroy()
    {
        if (!bound) return;
        acceptButton.onClick.RemoveListener(ConfirmDialog);
        backButton.onClick.RemoveListener(CloseBriefing);
    }
}
