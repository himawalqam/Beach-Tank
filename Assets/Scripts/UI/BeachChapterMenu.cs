using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Authored chapter cards in a touch-scrollable, snapping campaign strip.
/// </summary>
public sealed class BeachChapterMenu : MonoBehaviour
{
    [Serializable]
    public sealed class Chapter
    {
        public int id;
        public string title;
        [TextArea]
        public string description;
    }

    [SerializeField]
    private Chapter[] entries;
    [SerializeField]
    private Button[] cards;
    [SerializeField]
    private TextMeshProUGUI[] cardLabels;
    [SerializeField]
    private TextMeshProUGUI pageLabel;
    [SerializeField]
    private TextMeshProUGUI detailLabel;
    [SerializeField]
    private Button previousButton;
    [SerializeField]
    private Button nextButton;
    [SerializeField]
    private Button confirmButton;
    [SerializeField]
    private Button closeButton;
    [SerializeField]
    private BeachChapterScroll scroll;
    private const int VisibleCards = 5;
    private int page;
    private int selectedId;
    private int unlockedId;
    private int dragPage;
    private bool bound;
    private bool dragging;
    private bool entriesCurrent;
    private Action<int> selected;
    private Action[] cardActions;
    private Tween slide;
    private float step;
    private float dragStart;
    private int swipeEndedFrame = -1;
    private Vector2 lastViewport;
    private static readonly Color Ink = new Color32(24, 65, 79, 255);
    private static readonly Color Muted = new Color32(73, 104, 111, 255);
    private static readonly Color Gold = new Color32(174, 126, 47, 255);
    private BeachProgress shownProgress;
    private BeachStarRatingUI[] chapterStars;

    public bool IsOpen => gameObject.activeSelf;

    public int ChapterCount
    {
        get
        {
            EnsureEntries();
            return entries.Length;
        }
    }

    public int SelectedId => selectedId;

    public int Page => page;

    public static int PageCount(int count, int capacity) => capacity <= 0 ? 0 : (Mathf.Max(0, count) + capacity - 1) / capacity;

    public Chapter Find(int id)
    {
        EnsureEntries();
        return Array.Find(entries, e => e != null && e.id == id);
    }

    private void Awake() => EnsureEntries();

    private void EnsureEntries()
    {
        if (entriesCurrent) return;
        // Scene copies can retain old mission descriptions even when the chapter count still matches.
        entries = BeachChapterCatalog.CreateMenuEntries();
        entriesCurrent = true;
    }

    public void Open(int unlockedChapter, int currentChapter, Action<int> onSelected, BeachProgress progress = null)
    {
        shownProgress = progress ?? GetComponentInParent<BeachMainMenu>()?.Progress;
        EnsureEntries();
        Bind();
        unlockedId = BeachRuntimeCapabilities.SelectableChapter(unlockedChapter);
        selectedId = Mathf.Clamp(currentChapter, 1, unlockedId);
        selected = onSelected;
        dragging = false;
        swipeEndedFrame = -1;
        if (confirmButton != null)
        {
            confirmButton.gameObject.SetActive(false);
        }

        BeachUITransition.Set(gameObject, true);
        ApplyPresentation();
        Canvas.ForceUpdateCanvases();
        Layout();
        Render();
        MoveTo((selectedId - 1) / VisibleCards * VisibleCards, false);
    }

    private void Bind()
    {
        if (bound) return;
        cardActions = new Action[cards.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            int index = i;
            cardActions[i] = () => SelectCard(index);
            cards[i].onClick.AddListener(cardActions[i].Invoke);
        }

        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        if (confirmButton != null)
        {
            confirmButton.onClick.AddListener(Confirm);
        }

        closeButton.onClick.AddListener(Close);
        if (scroll != null)
        {
            scroll.Owner = this;
            scroll.onValueChanged.AddListener(OnScrollChanged);
        }

        bound = true;
    }

    public void Rebind()
    {
        Unbind();
        Bind();
    }

    private void SelectCard(int index)
    {
        if (!IsOpen || selected == null || dragging || swipeEndedFrame == Time.frameCount || index < 0 || index >= ChapterCount)
        {
            return;
        }

        if (entries[index].id > unlockedId)
        {
            detailLabel.text = "第 " + entries[index].id + " 章尚未开启 · 请先通关上一章";
            return;
        }

        selectedId = entries[index].id;
        Confirm();
    }

    public void Previous() => MoveTo((page - 1) * VisibleCards, true);

    public void Next() => MoveTo((page + 1) * VisibleCards, true);

    public void Close()
    {
        selected = null;
        slide?.Kill();
        BeachUITransition.Set(gameObject, false);
    }

    public void Confirm()
    {
        if (!IsOpen || dragging || Find(selectedId) == null || selectedId > unlockedId) return;
        var callback = selected;
        Close();
        callback?.Invoke(selectedId);
    }

    public void BeginSwipe()
    {
        slide?.Kill();
        dragging = true;
        dragPage = page;
        dragStart = scroll != null ? scroll.content.anchoredPosition.x : 0f;
    }

    public void EndSwipe(float lastDelta)
    {
        dragging = false;
        swipeEndedFrame = Time.frameCount;
        if (scroll == null || step <= 0f) return;
        scroll.StopMovement();
        float travelled = scroll.content.anchoredPosition.x - dragStart;
        int destination = Mathf.RoundToInt(-scroll.content.anchoredPosition.x / (step * VisibleCards));
        if (Mathf.Abs(travelled) > step * 0.18f && destination == dragPage)
        {
            destination = dragPage + (travelled < 0f ? 1 : -1);
        }

        MoveTo(destination * VisibleCards, true);
    }

    private void MoveTo(int first, bool animate)
    {
        if (scroll == null || step <= 0f) return;
        slide?.Kill();
        scroll.StopMovement();
        first = Mathf.Clamp(first, 0, (PageCount(ChapterCount, VisibleCards) - 1) * VisibleCards);
        float max = Mathf.Max(0f, scroll.content.rect.width - scroll.viewport.rect.width);
        Vector2 target = new Vector2(-Mathf.Min(first * step, max), 0f);
        page = first / VisibleCards;
        if (animate && Application.isPlaying)
        {
            slide = scroll.content.DOAnchorPos(target, 0.32f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }
        else
        {
            scroll.content.anchoredPosition = target;
        }

        UpdateNavigation();
    }

    private void OnScrollChanged(Vector2 ignored)
    {
        if (scroll == null || step <= 0f) return;
        float max = Mathf.Max(0f, scroll.content.rect.width - scroll.viewport.rect.width);
        page = -scroll.content.anchoredPosition.x >= max - 2f ? PageCount(ChapterCount, VisibleCards) - 1 : Mathf.Clamp(
            Mathf.RoundToInt(-scroll.content.anchoredPosition.x / (step * VisibleCards)),
            0,
            PageCount(ChapterCount, VisibleCards) - 1
        );
        UpdateNavigation();
    }

    private void UpdateNavigation()
    {
        int pages = PageCount(ChapterCount, VisibleCards);
        pageLabel.text = (page + 1).ToString("00") + " / " + pages.ToString("00") + " 页  ·  共 " + ChapterCount + " 章";
        previousButton.interactable = page > 0;
        nextButton.interactable = page + 1 < pages;
        RenderRoute();
    }

    private void LateUpdate()
    {
        if (scroll != null && scroll.viewport.rect.size != lastViewport)
        {
            int current = page;
            Layout();
            MoveTo(current * VisibleCards, false);
        }
    }

    public void Layout()
    {
        if (scroll == null) return;
        ApplyPresentation();
        lastViewport = scroll.viewport.rect.size;
        const float padding = 4f;
        float gap = Mathf.Clamp(lastViewport.x * 0.012f, 12f, 20f);
        float width = (lastViewport.x - padding * 2f - gap * (VisibleCards - 1)) / VisibleCards;
        step = width + gap;
        scroll.content.sizeDelta = new Vector2(step * cards.Length - gap + padding * 2f, lastViewport.y - 8f);
        for (int i = 0; i < cards.Length; i++)
        {
            var r = (RectTransform)cards[i].transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(width, lastViewport.y - 14f);
            r.anchoredPosition = new Vector2(padding + i * step, 0f);
        }
    }

    private void Render()
    {
        if (chapterStars == null) chapterStars = new BeachStarRatingUI[cards.Length];
        for (int i = 0; i < cards.Length && i < ChapterCount; i++)
        {
            var entry = entries[i];
            bool unlocked = entry.id <= unlockedId;
            // Locked cards still receive drags; their click callback refuses selection.
            cards[i].interactable = true;
            cardLabels[i].text = "<b>" + entry.title + "</b>\n<size=74%>"
                + BeachChapterCatalog.Get(entry.id).Memory + "</size>";
            Type(cardLabels[i], 31, 24, TextAlignmentOptions.MidlineLeft);
            Region(cardLabels[i].transform, 0.07f, 0.065f, 0.93f, 0.325f);
            var number = Label(cards[i].transform, "ChapterNumber", cardLabels[i]);
            number.text = entry.id.ToString("00");
            Type(number, 48, 36, TextAlignmentOptions.MidlineLeft);
            number.fontStyle = FontStyles.Bold;
            number.color = !unlocked ? Muted : Ink;
            Region(number.transform, 0.07f, 0.79f, 0.35f, 0.965f);
            var status = Label(cards[i].transform, "ChapterState", cardLabels[i]);
            status.text = !unlocked ? "通关 " + (entry.id - 1).ToString("00") + " 章开启" : entry.id == selectedId ? "当前航线" : entry.id < unlockedId ? "可重玩" : "可挑战";
            Type(status, 21, 18, TextAlignmentOptions.MidlineRight);
            status.color = entry.id == selectedId ? Gold : Muted;
            Region(status.transform, 0.35f, 0.82f, 0.93f, 0.94f);
            var body = scroll != null ? scroll.transform.parent : null;
            var paper = body != null ? body.GetComponent<UnityEngine.UI.Image>() : null;
            if (paper != null && paper.sprite != null)
            {
                cards[i].image.sprite = paper.sprite;
                cards[i].image.type = UnityEngine.UI.Image.Type.Sliced;
            }

            cards[i].image.color = !unlocked ? new Color32(225, 231, 223, 255) : entry.id == selectedId ? new Color32(223, 239, 231, 255) : new Color32(255, 251, 235, 255);
            var outline = cards[i].GetComponent<UnityEngine.UI.Outline>() ?? cards[i].gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);
            outline.enabled = entry.id == selectedId;
            var art = cards[i].transform.Find("Chart");
            if (art != null)
            {
                Region(art, 0.055f, 0.43f, 0.945f, 0.775f);
                art.GetComponent<Image>().color = unlocked ? Color.white : new Color(0.76f, 0.83f, 0.80f, 0.66f);
                art.GetComponent<Image>().raycastTarget = false;
            }

            if (chapterStars[i] == null) chapterStars[i] = BeachStarRatingUI.Create(cards[i].transform, "BestStars");
            Region(chapterStars[i].transform, 0.24f, 0.33f, 0.76f, 0.425f);
            chapterStars[i].Present(unlocked && shownProgress != null ? shownProgress.BestChapterStars(entry.id) : 0, false, null, true);

            var colors = cards[i].colors;
            colors.normalColor = colors.selectedColor = Color.white;
            colors.highlightedColor = new Color32(225, 243, 241, 255);
            colors.pressedColor = new Color32(190, 222, 218, 255);
            cards[i].colors = colors;
        }

        var chosen = Find(selectedId);
        detailLabel.text = chosen == null ? "选择出击章节" : "<b>第 " + chosen.id.ToString("00") + " 章 · " + chosen.title
            + "</b>\n<size=78%>" + BeachChapterCatalog.Get(chosen.id).Briefing + "</size>\n<size=68%>通关获星 · 二星 60 / 三星 85 分 · 奖励 26 / 39 / 60 金币 · 重玩仅补差额</size>";
        if (confirmButton != null)
        {
            confirmButton.interactable = chosen != null && chosen.id <= unlockedId;
        }

        UpdateNavigation();
    }

    private void ApplyPresentation()
    {
        if (scroll == null) return;
        var body = scroll.transform.parent;
        if (body == null) return;
        var oldHeader = body.Find("MobileHeader");
        if (oldHeader != null) oldHeader.gameObject.SetActive(false);
        var heading = body.Find("Heading")?.GetComponent<TextMeshProUGUI>();
        if (heading != null)
        {
            heading.text = "选择航线";
            Type(heading, 42, 32, TextAlignmentOptions.MidlineLeft);
            Region(heading.transform, 0.04f, 0.875f, 0.72f, 0.975f);
        }

        Region(closeButton.transform, 0.80f, 0.885f, 0.96f, 0.965f);
        Region(scroll.transform, 0.04f, 0.285f, 0.96f, 0.755f);
        Region(detailLabel.transform, 0.05f, 0.13f, 0.95f, 0.26f);
        Type(detailLabel, 27, 21, TextAlignmentOptions.MidlineLeft);
        Region(previousButton.transform, 0.04f, 0.035f, 0.225f, 0.12f);
        Region(nextButton.transform, 0.775f, 0.035f, 0.96f, 0.12f);
        Region(pageLabel.transform, 0.26f, 0.065f, 0.74f, 0.125f);
        Type(pageLabel, 24, 21, TextAlignmentOptions.Center);
        var note = body.Find("Note")?.GetComponent<TextMeshProUGUI>();
        if (note != null)
        {
            note.text = "左右滑动浏览 · 点击已开启章节选择";
            Type(note, 20, 17, TextAlignmentOptions.Center);
            note.color = Muted;
            Region(note.transform, 0.25f, 0.02f, 0.75f, 0.065f);
        }
    }

    private void RenderRoute()
    {
        if (scroll == null) return;
        var body = scroll.transform.parent;
        for (int i = 0; i < 5; i++)
        {
            int chapter = i == 0 ? 1 : i == 1 ? 6 : i == 2 ? 13 : i == 3 ? 19 : 23;
            var act = BeachCampaignCatalog.ActForChapter(chapter);
            string name = "CampaignAct" + i;
            var panel = body.Find(name)?.GetComponent<UnityEngine.UI.Image>();
            if (panel == null)
            {
                panel = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                panel.transform.SetParent(body, false);
                panel.raycastTarget = false;
            }

            int first = page * VisibleCards + 1;
            int last = Mathf.Min(first + VisibleCards - 1, ChapterCount);
            bool current = first <= act.Last && last >= act.First;
            panel.color = current ? new Color32(29, 88, 101, 255) : act.First <= unlockedId ? new Color32(214, 228, 216, 255) : new Color32(230, 231, 218, 255);
            float left = 0.04f + i * 0.185f;
            Region(panel.transform, left, 0.79f, left + 0.175f, 0.855f);
            var label = Label(panel.transform, "Label", pageLabel);
            label.text = act.Title + " <size=75%>" + act.First.ToString("00") + "–" + act.Last.ToString("00") + "</size>";
            Type(label, 21, 18, TextAlignmentOptions.Center);
            label.color = current ? new Color32(255, 248, 221, 255) : Muted;
            Region(label.transform, 0.03f, 0.05f, 0.97f, 0.95f);
        }
    }

    private static TextMeshProUGUI Label(Transform parent, string name, TextMeshProUGUI template)
    {
        var label = parent.Find(name)?.GetComponent<TextMeshProUGUI>();
        if (label != null) return label;
        label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.font = template.font;
        return label;
    }

    private static void Type(TextMeshProUGUI label, float size, float minimum, TextAlignmentOptions alignment)
    {
        label.color = Ink;
        label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = minimum;
        label.enableAutoSizing = true;
        label.enableWordWrapping = true;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.alignment = alignment;
        label.margin = Vector4.zero;
        label.raycastTarget = false;
    }

    private static void Region(Transform target, float x, float y, float right, float top)
    {
        if (target != null) BeachUILayout.Region((RectTransform)target, new Vector2(x, y), new Vector2(right, top));
    }

    private void OnDisable()
    {
        selected = null;
        slide?.Kill();
        dragging = false;
    }

    private void OnDestroy()
    {
        slide?.Kill();
        Unbind();
    }

    private void Unbind()
    {
        if (!bound) return;
        for (int i = 0; cardActions != null && i < cards.Length && i < cardActions.Length; i++)
        {
            if (cards[i] != null && cardActions[i] != null)
            {
                cards[i].onClick.RemoveListener(cardActions[i].Invoke);
            }
        }

        previousButton.onClick.RemoveListener(Previous);
        nextButton.onClick.RemoveListener(Next);
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(Confirm);
        }

        closeButton.onClick.RemoveListener(Close);
        if (scroll != null)
        {
            scroll.onValueChanged.RemoveListener(OnScrollChanged);
        }

        bound = false;
    }
}
