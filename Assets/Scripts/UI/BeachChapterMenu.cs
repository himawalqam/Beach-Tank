using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A fixed number of cards presents any number of authored chapters.</summary>
public sealed class BeachChapterMenu : MonoBehaviour
{
    [Serializable] public sealed class Chapter
    {
        public int id;
        public string title;
        [TextArea] public string description;
    }

    [SerializeField] private Chapter[] entries;
    [SerializeField] private Button[] cards;
    [SerializeField] private TextMeshProUGUI[] cardLabels;
    [SerializeField] private TextMeshProUGUI pageLabel, detailLabel;
    [SerializeField] private Button previousButton, nextButton, confirmButton, closeButton;
    private int page, selectedId, unlockedId;
    private bool bound;
    private Action<int> selected;
    private Action[] cardActions;

    public bool IsOpen => gameObject.activeSelf;
    public int ChapterCount { get { EnsureEntries(); return entries.Length; } }
    public int SelectedId => selectedId;
    public int Page => page;
    public static int PageCount(int count, int capacity) => capacity <= 0 ? 0 : (Mathf.Max(0, count) + capacity - 1) / capacity;
    public Chapter Find(int id) { EnsureEntries(); return Array.Find(entries, entry => entry != null && entry.id == id); }

    private void Awake() => EnsureEntries();

    private void EnsureEntries()
    {
        if (entries == null || entries.Length != BeachChapterCatalog.ChapterCount)
            entries = BeachChapterCatalog.CreateMenuEntries();
    }

    public void Open(int unlockedChapter, int currentChapter, Action<int> onSelected)
    {
        EnsureEntries();
        Bind();
        unlockedId = BeachRuntimeCapabilities.SelectableChapter(unlockedChapter);
        selectedId = currentChapter;
        int index = entries == null ? -1 : Array.FindIndex(entries, entry => entry != null && entry.id == currentChapter);
        page = index < 0 || cards.Length == 0 ? 0 : index / cards.Length;
        gameObject.SetActive(true);
        selected = onSelected;
        Render();
        if (confirmButton.interactable) confirmButton.Select();
    }

    private void Bind()
    {
        if (bound) return;
        cardActions = new Action[cards.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            int slot = i;
            cardActions[i] = () => SelectCard(slot);
            cards[i].onClick.AddListener(cardActions[i].Invoke);
        }
        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        confirmButton.onClick.AddListener(Confirm);
        closeButton.onClick.AddListener(Close);
        bound = true;
    }

    private void SelectCard(int slot)
    {
        int index = page * cards.Length + slot;
        if (index < 0 || index >= ChapterCount || entries[index] == null || entries[index].id > unlockedId) return;
        selectedId = entries[index].id;
        Render();
    }

    public void Previous() { if (page > 0) { page--; Render(); } }
    public void Next() { if (page + 1 < PageCount(ChapterCount, cards.Length)) { page++; Render(); } }
    public void Close() { selected = null; gameObject.SetActive(false); }

    public void Confirm()
    {
        if (Find(selectedId) == null || selectedId > unlockedId) return;
        var callback = selected;
        Close();
        callback?.Invoke(selectedId);
    }

    private void Render()
    {
        int count = PageCount(ChapterCount, cards.Length);
        page = Mathf.Clamp(page, 0, Mathf.Max(0, count - 1));
        int start = page * cards.Length;
        pageLabel.text = ChapterCount == 0 ? "暂无章节" : "章节 " + entries[start].id + "—" + entries[Mathf.Min(start + cards.Length, ChapterCount) - 1].id + "   /   " + (page + 1) + " · " + count;
        previousButton.interactable = page > 0;
        nextButton.interactable = page + 1 < count;
        for (int i = 0; i < cards.Length; i++)
        {
            int index = start + i;
            bool visible = index < ChapterCount && entries[index] != null;
            cards[i].gameObject.SetActive(visible);
            if (!visible) continue;
            Chapter entry = entries[index];
            bool unlocked = entry.id <= unlockedId;
            cards[i].interactable = unlocked;
            cardLabels[i].text = "第 " + entry.id + " 章\n" + entry.title + "\n<size=70%>" + (!unlocked ? "通关上一章开启" : entry.id == selectedId ? "当前选择" : "点击查看目标") + "</size>";
            cards[i].image.color = !unlocked ? new Color32(118, 142, 151, 255) : entry.id == selectedId ? new Color32(226, 116, 98, 255) : new Color32(42, 145, 180, 255);
        }
        BeachUILayout.Row(cards, new Rect(0.05f, 0.46f, 0.90f, 0.29f));
        Chapter chosen = Find(selectedId);
        detailLabel.text = chosen == null ? "选择章节查看目标" : "第 " + chosen.id + " 章 · " + chosen.title + "\n" + chosen.description;
        confirmButton.interactable = chosen != null && chosen.id <= unlockedId;
    }

    private void OnDisable() { selected = null; }
    private void OnDestroy()
    {
        if (!bound) return;
        for (int i = 0; i < cards.Length; i++) if (cards[i] != null) cards[i].onClick.RemoveListener(cardActions[i].Invoke);
        previousButton.onClick.RemoveListener(Previous);
        nextButton.onClick.RemoveListener(Next);
        confirmButton.onClick.RemoveListener(Confirm);
        closeButton.onClick.RemoveListener(Close);
    }
}
