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
    private const int VisibleCards = 3;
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

    public void Open(int unlockedChapter, int currentChapter, Action<int> onSelected)
    {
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
        pageLabel.text = "海岸航线  /  " + (page + 1).ToString("00") + " — " + pages.ToString("00") + "   ·   左右滑动选择章节";
        previousButton.interactable = page > 0;
        nextButton.interactable = page + 1 < pages;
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
        lastViewport = scroll.viewport.rect.size;
        float gap = Mathf.Clamp(lastViewport.x * 0.018f, 12f, 26f);
        float width = (lastViewport.x - gap * 2.5f) / 3.15f;
        step = width + gap;
        scroll.content.sizeDelta = new Vector2(step * cards.Length - gap, lastViewport.y - 8f);
        for (int i = 0; i < cards.Length; i++)
        {
            var r = (RectTransform)cards[i].transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(width, lastViewport.y - 14f);
            r.anchoredPosition = new Vector2(i * step, 0f);
        }
    }

    private void Render()
    {
        for (int i = 0; i < cards.Length && i < ChapterCount; i++)
        {
            var entry = entries[i];
            bool unlocked = entry.id <= unlockedId;
            // Locked cards still receive drags; their click callback refuses selection.
            cards[i].interactable = true;
            cardLabels[i].text = "<size=65%>" + BeachCampaignCatalog.ActForChapter(entry.id).Tag + " · "
                + entry.id.ToString("00") + "</size>\n<b>" + entry.title + "</b>\n<size=70%>"
                + BeachChapterCatalog.Get(entry.id).Memory.Replace("，", "，\n") + "</size>\n<size=60%>"
                + (!unlocked ? "通关上一章开启" : entry.id == selectedId ? "已选择 · 准备出击" : "点击选择航线") + "</size>";
            cards[i].image.color = !unlocked ? new Color32(135, 153, 161, 255) : entry.id == selectedId ? new Color32(255, 222, 151, 255) : Color.white;
            var art = cards[i].transform.Find("Chart");
            if (art != null)
            {
                art.GetComponent<Image>().color = unlocked ? Color.white : new Color(0.55f, 0.65f, 0.68f, 1f);
            }
        }

        var chosen = Find(selectedId);
        detailLabel.text = chosen == null ? "选择出击章节" : "第 " + chosen.id + " 章 · " + chosen.title
            + "\n<size=75%>" + BeachChapterCatalog.Get(chosen.id).Briefing + "</size>";
        if (confirmButton != null)
        {
            confirmButton.interactable = chosen != null && chosen.id <= unlockedId;
        }

        UpdateNavigation();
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
