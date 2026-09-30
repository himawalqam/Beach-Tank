using TMPro;
using UnityEngine;

[DefaultExecutionOrder(-250)]
public sealed class BeachMainMenu : MonoBehaviour
{
    [SerializeField] private BeachCharacterCatalog characters;
    [SerializeField] private BeachRewardedAds ads;
    [SerializeField] private BeachLayoutEditor layoutEditor;
    [SerializeField] private GameObject home, characterPanel, adPanel;
    [SerializeField] private TextMeshProUGUI wallet, chapterDetail, status, characterDetail, adDetail;
    [SerializeField] private UnityEngine.UI.Button startButton, layoutButton, charactersButton, closeCharacters, unlockCharacter, skipAd, simulateAd, weaponReward;
    [SerializeField] private UnityEngine.UI.Button[] chapters, characterButtons;
    [SerializeField] private BeachChapterMenu chapterMenu;
    [SerializeField] private UnityEngine.UI.Button chapterSelectButton;
    private BeachProgress progress;
    private BeachProfile profile;
    private int chapter = 1, selectedCharacter;
    private bool busy;
    private CanvasGroup homeInteraction;
    public BeachProfile Profile => profile;
    private void Start()
    {
        Time.timeScale = 1f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        homeInteraction = home.GetComponent<CanvasGroup>();
        if (homeInteraction == null) homeInteraction = home.AddComponent<CanvasGroup>();
        progress = BeachProgressStore.Load(); profile = BeachProfileStore.Load(); chapter = profile.unlockedChapter;
        startButton.onClick.AddListener(Launch);
        if (chapterMenu != null && chapterSelectButton != null)
        {
            chapterMenu.Close();
            chapterSelectButton.onClick.AddListener(OpenChapters);
        }
        layoutButton.onClick.AddListener(() => layoutEditor.Open(profile));
        charactersButton.onClick.AddListener(() => { selectedCharacter = Mathf.Max(0, System.Array.FindIndex(characters.characters, e => e.id == profile.selectedCharacter)); characterPanel.SetActive(true); RenderCharacter(); });
        closeCharacters.onClick.AddListener(() => characterPanel.SetActive(false));
        unlockCharacter.onClick.AddListener(ClaimCharacter);
        weaponReward.onClick.AddListener(ClaimWeapon);
        skipAd.onClick.AddListener(CancelAd); simulateAd.onClick.AddListener(ads.SimulateCompleted);
        for (int i = 0; i < chapters.Length; i++) { int index = i + 1; chapters[i].onClick.AddListener(() => { chapter = index; Render(); }); }
        for (int i = 0; i < characterButtons.Length; i++) { int index = i; characterButtons[i].onClick.AddListener(() => { selectedCharacter = index; RenderCharacter(); }); }
        adPanel.SetActive(false); characterPanel.SetActive(false); layoutEditor.gameObject.SetActive(false); Render();
    }
    private void Update()
    {
        if (homeInteraction != null) homeInteraction.interactable = !busy && !characterPanel.activeSelf && !layoutEditor.gameObject.activeSelf && (chapterMenu == null || !chapterMenu.IsOpen);
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (adPanel.activeSelf) CancelAd();
        else if (chapterMenu != null && chapterMenu.IsOpen) chapterMenu.Close();
        else if (layoutEditor.gameObject.activeSelf) layoutEditor.gameObject.SetActive(false);
        else characterPanel.SetActive(false);
    }
    private void Render()
    {
        wallet.text = "金币 " + progress.Coins + "   /   武器 Lv." + progress.WeaponLevel;
        BeachChapterDefinition definition = BeachChapterCatalog.Get(chapter);
        chapterDetail.text = "第 " + chapter + " 章 · " + definition.Title
            + "\n独立任务 · 关卡 " + ((chapter - 1) * BeachRunModel.WaveCount + 1) + "—" + (chapter * BeachRunModel.WaveCount)
            + " / " + (BeachChapterCatalog.ChapterCount * BeachRunModel.WaveCount) + "\n" + definition.Briefing;
        if (chapterMenu != null)
        {
            var entry = chapterMenu.Find(chapter);
            if (entry != null) chapterDetail.text = "第 " + entry.id + " 章 · " + entry.title + "\n" + entry.description;
            startButton.GetComponentInChildren<TextMeshProUGUI>().text = "继续挑战 · 第 " + chapter + " 章";
        }
        for (int i = 0; i < chapters.Length; i++)
        {
            int selectable = BeachRuntimeCapabilities.SelectableChapter(profile.unlockedChapter);
            chapters[i].interactable = !busy && i + 1 <= selectable;
            chapters[i].GetComponentInChildren<TextMeshProUGUI>().text = "第 " + (i + 1) + " 章\n<size=65%>" + (i + 1 > selectable ? "通关上一章开启" : i + 1 == chapter ? "当前出击" : "点击选择") + "</size>";
        }
        weaponReward.interactable = !busy && progress.WeaponLevel < BeachProgress.MaxWeaponLevel;
        weaponReward.GetComponentInChildren<TextMeshProUGUI>().text = progress.WeaponLevel >= BeachProgress.MaxWeaponLevel ? "武器已满级" : "观看广告 · 武器强化";
        startButton.interactable = !busy;
        if (chapterSelectButton != null) chapterSelectButton.interactable = !busy;
        status.text = BeachProgressStore.Status + (string.IsNullOrEmpty(BeachProfileStore.Status) ? "" : "\n" + BeachProfileStore.Status);
    }
    private void OpenChapters()
    {
        if (busy || characterPanel.activeSelf || layoutEditor.gameObject.activeSelf) return;
        chapterMenu.Open(profile.unlockedChapter, chapter, id => { chapter = id; Render(); });
    }
    private void RenderCharacter()
    {
        var entry = characters.characters[selectedCharacter]; bool owned = profile.unlockedCharacters.Contains(entry.id);
        characterDetail.text = entry.title + "\n" + (!entry.Available ? "等待新角色素材 · 现在沿用原角色" : owned ? "已解锁 · 可直接出击" : "完整观看广告后永久解锁");
        unlockCharacter.interactable = entry.Available;
        unlockCharacter.GetComponentInChildren<TextMeshProUGUI>().text = !entry.Available ? "素材未就绪" : owned ? "使用此角色" : "观看广告 · 解锁角色";
        for (int i = 0; i < characterButtons.Length && i < characters.characters.Length; i++)
        {
            var item = characters.characters[i];
            characterButtons[i].GetComponentInChildren<TextMeshProUGUI>().text = item.title + "\n<size=65%>"
                + (profile.selectedCharacter == item.id ? "当前角色" : profile.unlockedCharacters.Contains(item.id) ? "已解锁" : "广告解锁") + "</size>";
            var portrait = characterButtons[i].transform.Find("Portrait");
            if (portrait != null) portrait.GetComponent<UnityEngine.UI.Image>().sprite = item.portrait;
        }
    }
    private void ClaimCharacter()
    {
        var entry = characters.characters[selectedCharacter];
        if (busy || !entry.Available) return;
        if (profile.unlockedCharacters.Contains(entry.id)) { profile.selectedCharacter = entry.id; BeachProfileStore.Save(profile); RenderCharacter(); Render(); return; }
        string id = entry.id;
        RequestAd("解锁 " + entry.title + " · 永久保留", () => { profile.Unlock(id); profile.selectedCharacter = id; BeachProfileStore.Save(profile); RenderCharacter(); });
    }
    private void ClaimWeapon()
    {
        if (busy || progress.WeaponLevel >= BeachProgress.MaxWeaponLevel) return;
        RequestAd("永久武器强化 · 伤害 +10%", () => { if (progress.GrantRewardedUpgrade()) BeachProgressStore.Save(progress); });
    }
    private void RequestAd(string reward, System.Action complete)
    {
        busy = true; adPanel.SetActive(true);
        adDetail.text = reward + "\n此处有广告 · 目前未接入真实广告 SDK\n关闭不发奖" + (BeachRuntimeCapabilities.DesktopTesting ? " · 可模拟完整观看" : "");
        simulateAd.GetComponentInChildren<TextMeshProUGUI>().text = "模拟完整观看";
        simulateAd.gameObject.SetActive(BeachRuntimeCapabilities.DesktopTesting); Render();
        ads.Request(watched => { busy = false; adPanel.SetActive(false); if (watched) complete(); Render(); });
    }
    private void CancelAd() { ads.Cancel(); adPanel.SetActive(false); busy = false; Render(); }
    private void Launch()
    {
        if (busy) return;
        if (BeachSceneFlow.Launch(chapter) == null) { status.text = "请先选择章节"; return; }
        busy = true; Render(); status.text = "正在前往海岸…";
    }
    private void OnDisable() { if (ads != null) ads.Cancel(); }
}
