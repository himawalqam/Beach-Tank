using TMPro;
using UnityEngine;

[DefaultExecutionOrder(-250)]
public sealed class BeachMainMenu : MonoBehaviour
{
    [SerializeField]
    private BeachCharacterCatalog characters;
    [SerializeField]
    private BeachRewardedAds ads;
    [SerializeField]
    private BeachLayoutEditor layoutEditor;
    [SerializeField]
    private GameObject home;
    [SerializeField]
    private UnityEngine.UI.Image lobbyBackground;
    [SerializeField]
    private Sprite courtyardBackground;
    [SerializeField]
    private Sprite kingdomBackground;
    [SerializeField]
    private GameObject characterPanel;
    [SerializeField]
    private GameObject adPanel;
    [SerializeField]
    private TextMeshProUGUI wallet;
    [SerializeField]
    private TextMeshProUGUI chapterDetail;
    [SerializeField]
    private TextMeshProUGUI status;
    [SerializeField]
    private TextMeshProUGUI characterDetail;
    [SerializeField]
    private TextMeshProUGUI adDetail;
    [SerializeField]
    private UnityEngine.UI.Button startButton;
    [SerializeField]
    private UnityEngine.UI.Button layoutButton;
    [SerializeField]
    private UnityEngine.UI.Button charactersButton;
    [SerializeField]
    private UnityEngine.UI.Button closeCharacters;
    [SerializeField]
    private UnityEngine.UI.Button unlockCharacter;
    [SerializeField]
    private UnityEngine.UI.Button skipAd;
    [SerializeField]
    private UnityEngine.UI.Button simulateAd;
    [SerializeField]
    private UnityEngine.UI.Button weaponReward;
    [SerializeField]
    private UnityEngine.UI.Button[] chapters;
    [SerializeField]
    private UnityEngine.UI.Button[] characterButtons;
    [SerializeField]
    private BeachChapterMenu chapterMenu;
    [SerializeField]
    private UnityEngine.UI.Button chapterSelectButton;
    [SerializeField]
    private UnityEngine.UI.Button tacticalPrototypeButton;
    [SerializeField]
    private BeachSceneLoader sceneLoader;
    [SerializeField]
    private BeachAudio soundscape;
    [SerializeField]
    private UnityEngine.UI.Image heroPortrait;
    [SerializeField]
    private TextMeshProUGUI heroName;
    [SerializeField]
    private UnityEngine.UI.Button supportButton;
    [SerializeField]
    private UnityEngine.UI.Button exitButton;
    [SerializeField]
    private UnityEngine.UI.Button confirmExit;
    [SerializeField]
    private UnityEngine.UI.Button cancelExit;
    [SerializeField]
    private GameObject exitPanel;
    [SerializeField]
    private TextMeshProUGUI exitDetail;
    [SerializeField]
    private BeachRosterStrip characterScroll;
    [SerializeField]
    private GameObject resumePanel;
    [SerializeField]
    private TextMeshProUGUI checkpointDetail;
    [SerializeField]
    private UnityEngine.UI.Button continueChapter;
    [SerializeField]
    private UnityEngine.UI.Button restartChapter;
    [SerializeField]
    private UnityEngine.UI.Button cancelContinue;
    [SerializeField]
    private TextMeshProUGUI buildVersionLabel;
    [SerializeField]
    private UnityEngine.UI.Button characterInfo;
    [SerializeField]
    private BeachCharacterProfileUI characterProfile;
    private BeachProgress progress;
    private BeachProfile profile;
    private BeachRewardService rewards;
    private int chapter = 1;
    private int selectedCharacter;
    private bool busy;
    private string notice = "";
    private CanvasGroup homeInteraction;
    private BeachShopUI shop;
    private BeachCrystalConfirmation crystalConfirmation;
    private BeachCampaignPresentation campaignUI;
    private UnityEngine.UI.RawImage lobbyWeaponArt;
    private TextMeshProUGUI lobbyWeaponTitle;

    public bool CrystalConfirmationOpen => crystalConfirmation != null && crystalConfirmation.IsOpen;

    public BeachProfile Profile => profile;

    public string CharacterId => profile != null ? profile.selectedCharacter : BeachCharacterCatalog.DefaultId;

    public BeachProgress Progress => progress;

    public BeachCharacterCatalog Characters => characters;

    public void RefreshMenu() => Render();

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        homeInteraction = home.GetComponent<CanvasGroup>();
        if (homeInteraction == null)
        {
            homeInteraction = home.AddComponent<CanvasGroup>();
        }

        profile = BeachProfileStore.Load();
        progress = BeachProgressStore.Load(profile, characters);
        campaignUI = GetComponent<BeachCampaignPresentation>();
        chapter = profile.unlockedChapter;
        rewards = new BeachRewardService(progress, BeachProgressStore.Save);
        crystalConfirmation = new BeachCrystalConfirmation(exitPanel, exitDetail, confirmExit, cancelExit);
        int equipped = System.Array.FindIndex(characters.characters, e => e.id == profile.selectedCharacter);
        if (equipped < 0 || !characters.characters[equipped].Available || !OwnsCharacter(equipped))
        {
            profile.selectedCharacter = BeachCharacterCatalog.DefaultId;
            BeachProfileStore.Save(profile);
        }

        if (soundscape != null)
        {
            soundscape.ApplySettings(profile);
        }

        startButton.onClick.AddListener(Launch);
        if (tacticalPrototypeButton != null)
        {
            tacticalPrototypeButton.onClick.AddListener(LaunchTacticalPrototype);
        }

        if (chapterMenu != null && chapterSelectButton != null)
        {
            chapterMenu.Close();
            chapterSelectButton.onClick.AddListener(OpenChapters);
        }

        layoutButton.onClick.AddListener(() => layoutEditor.Open(profile));
        charactersButton.onClick.AddListener(() =>
        {
            selectedCharacter = Mathf.Max(0, System.Array.FindIndex(characters.characters, e => e.id == profile.selectedCharacter));
            BeachUITransition.Set(characterPanel, true);
            RenderCharacter();
            if (characterScroll != null)
            {
                characterScroll.Show(0);
            }
        });
        closeCharacters.onClick.AddListener(() => BeachUITransition.Set(characterPanel, false));
        unlockCharacter.onClick.AddListener(ClaimCharacter);
        if (characterInfo != null)
        {
            characterInfo.onClick.AddListener(() => characterProfile.Open(characters.characters[selectedCharacter]));
        }

        shop = GetComponent<BeachShopUI>();
        weaponReward.onClick.AddListener(() =>
        {
            if (shop != null)
            {
                shop.Open();
            }
            else
            {
                ClaimWeapon();
            }
        });
        skipAd.onClick.AddListener(CancelAd);
        simulateAd.onClick.AddListener(ads.ConfirmAd);
        if (supportButton != null)
        {
            supportButton.onClick.AddListener(SupportAuthor);
        }

        if (exitButton != null)
        {
            exitButton.onClick.AddListener(() =>
            {
                if (!busy)
                {
                    exitDetail.text = "结束本次海岸之旅？\n已保存的金币、角色与设置会保留。";
                    BeachUITransition.Set(exitPanel, true);
                }
            });
        }

        if (cancelExit != null)
        {
            cancelExit.onClick.AddListener(() => BeachUITransition.Set(exitPanel, false));
        }

        if (confirmExit != null)
        {
            confirmExit.onClick.AddListener(QuitGame);
        }

        if (continueChapter != null)
        {
            continueChapter.onClick.AddListener(Launch);
        }

        if (restartChapter != null)
        {
            restartChapter.onClick.AddListener(Launch);
        }

        if (cancelContinue != null)
        {
            cancelContinue.onClick.AddListener(() => BeachUITransition.Set(resumePanel, false));
        }

        for (int i = 0; i < chapters.Length; i++)
        {
            int index = i + 1;
            chapters[i].onClick.AddListener(() =>
            {
                chapter = index;
                Render();
            });
        }

        for (int i = 0; i < characterButtons.Length; i++)
        {
            int index = i;
            characterButtons[i].onClick.AddListener(() => SelectCharacter(index));
        }

        BeachUITransition.Set(adPanel, false, true);
        BeachUITransition.Set(characterPanel, false, true);
        BeachUITransition.Set(exitPanel, false, true);
        BeachUITransition.Set(resumePanel, false, true);
        BeachUITransition.Set(layoutEditor.gameObject, false, true);
        Render();
        BeachUITransition.Set(home, false, true);
        BeachUITransition.Set(home, true);
        if (campaignUI != null)
        {
            campaignUI.InitializeHub(profile, Application.isPlaying);
        }
    }

    private void Update()
    {
        if (campaignUI != null && campaignUI.IsOpen)
        {
            if (homeInteraction != null) homeInteraction.interactable = false;
            if (Input.GetKeyDown(KeyCode.Escape)) campaignUI.CloseBriefing();
            return;
        }

        if (CrystalConfirmationOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                crystalConfirmation.Close();
            }

            return;
        }

        if (homeInteraction != null)
        {
            homeInteraction.interactable = !busy && !characterPanel.activeSelf && !layoutEditor.gameObject.activeSelf && (exitPanel == null || !exitPanel.activeSelf) && (resumePanel == null || !resumePanel.activeSelf) && (chapterMenu == null || !chapterMenu.IsOpen) && (shop == null || !shop.IsOpen);
        }

        if (busy && adPanel.activeSelf && ads != null && ads.Pending && !BeachRuntimeCapabilities.DesktopTesting && !ads.NeedsConsent)
        {
            if (adDetail.text != ads.StatusMessage)
            {
                adDetail.text = ads.StatusMessage;
            }

            if (simulateAd.gameObject.activeSelf)
            {
                simulateAd.gameObject.SetActive(false);
            }
        }

        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (characterProfile != null && characterProfile.IsOpen)
        {
            characterProfile.Close();
            return;
        }

        if (adPanel.activeSelf)
        {
            CancelAd();
        }
        else if (resumePanel != null && resumePanel.activeSelf)
        {
            BeachUITransition.Set(resumePanel, false);
        }
        else if (exitPanel != null && exitPanel.activeSelf)
        {
            BeachUITransition.Set(exitPanel, false);
        }
        else if (chapterMenu != null && chapterMenu.IsOpen)
        {
            chapterMenu.Close();
        }
        else if (layoutEditor.gameObject.activeSelf)
        {
            BeachUITransition.Set(layoutEditor.gameObject, false);
        }
        else
        {
            BeachUITransition.Set(characterPanel, false);
        }
    }

    private void Render()
    {
        Sprite background = chapter <= 14 ? courtyardBackground : kingdomBackground;
        if (lobbyBackground != null && background != null && lobbyBackground.sprite != background)
        {
            lobbyBackground.sprite = background;
        }

        if (campaignUI != null)
        {
            campaignUI.RefreshHub(profile, progress);
        }

        if (buildVersionLabel != null)
        {
            bool developer = BeachRuntimeCapabilities.DeveloperVersion;
            buildVersionLabel.gameObject.SetActive(developer);
            if (developer)
            {
                buildVersionLabel.text = "V" + Application.version + " · 开发版";
            }
        }

        wallet.text = progress.Coins.ToString("N0") + " 金币   ·   " + progress.Crystals + " 海晶";
        if (supportButton != null)
        {
            supportButton.GetComponentInChildren<TextMeshProUGUI>().text = "支持作者\n<size=70%>海晶+1 · " + progress.CampRewardsRemaining(BeachRewardService.UtcDay) + "/" + BeachRewardService.CampDailyLimit + "</size>";
            supportButton.interactable = !busy && rewards.CanOffer(BeachRewardPlacement.CampCrystal, BeachRewardService.UtcDay);
        }

        var hero = characters.Find(profile.selectedCharacter);
        if (heroPortrait != null && hero != null)
        {
            heroPortrait.sprite = hero.portrait;
        }

        if (heroName != null && hero != null)
        {
            RenderLobbyLoadout(hero);
        }

        BeachChapterDefinition definition = BeachChapterCatalog.Get(chapter);
        chapterDetail.text = "第 " + chapter + " 章 · " + definition.Title;
        if (chapterMenu != null)
        {
            var entry = chapterMenu.Find(chapter);
            if (entry != null)
            {
                chapterDetail.text = "第 " + entry.id + " 章 · " + entry.title;
            }

            startButton.GetComponentInChildren<TextMeshProUGUI>().text = "出击\n<size=75%>第 " + chapter.ToString("00") + " 章</size>";
        }

        for (int i = 0; i < chapters.Length; i++)
        {
            int selectable = BeachRuntimeCapabilities.SelectableChapter(profile.unlockedChapter);
            chapters[i].interactable = !busy && i + 1 <= selectable;
            chapters[i].GetComponentInChildren<TextMeshProUGUI>().text = "第 " + (i + 1) + " 章\n<size=80%>" + (i + 1 > selectable ? "通关上一章开启" : i + 1 == chapter ? "当前出击" : "点击选择") + "</size>";
        }

        weaponReward.interactable = !busy;
        weaponReward.GetComponentInChildren<TextMeshProUGUI>().text = "海岸商店";
        startButton.interactable = !busy;
        if (chapterSelectButton != null)
        {
            chapterSelectButton.interactable = !busy;
        }

        status.text = BeachProgressStore.Status + (string.IsNullOrEmpty(BeachProfileStore.Status) ? "" : "\n" + BeachProfileStore.Status) + notice;
    }

    private void OpenChapters()
    {
        if (busy || characterPanel.activeSelf || layoutEditor.gameObject.activeSelf) return;
        chapterMenu.Open(profile.unlockedChapter, chapter, id =>
        {
            chapter = id;
            Render();
        }, progress);
    }

    private void RenderLobbyLoadout(BeachCharacterCatalog.Entry hero)
    {
        int weapon = BeachEconomy.SelectedWeapon(progress, CharacterId);
        var plate = home.transform.Find("HeroPlate") as RectTransform;
        if (plate == null || heroPortrait == null)
        {
            heroName.text = hero.title + "\n<size=80%>" + BeachWeaponCatalog.Title(weapon) + " · 已就绪</size>";
            return;
        }

        var artSource = GetComponent<BeachShopPresentation>();
        if (lobbyWeaponArt == null)
        {
            var slot = new GameObject("WeaponArtSlot", typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(plate, false);
            BeachUILayout.Region(slot, new Vector2(0.035f, 0.12f), new Vector2(0.49f, 0.88f));
            lobbyWeaponArt = new GameObject("WeaponArtwork", typeof(RectTransform), typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
            lobbyWeaponArt.transform.SetParent(slot, false);
            BeachUILayout.Region(lobbyWeaponArt.rectTransform, Vector2.zero, Vector2.one);
            lobbyWeaponArt.raycastTarget = false;
            var fit = lobbyWeaponArt.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 2f;
            lobbyWeaponTitle = new GameObject("WeaponTitle", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            lobbyWeaponTitle.transform.SetParent(plate, false);
            lobbyWeaponTitle.font = heroName.font;
            lobbyWeaponTitle.color = new Color32(255, 244, 214, 255);
            lobbyWeaponTitle.raycastTarget = false;
            lobbyWeaponTitle.enableAutoSizing = true;
            lobbyWeaponTitle.fontSize = lobbyWeaponTitle.fontSizeMax = 27;
            lobbyWeaponTitle.fontSizeMin = 18;
            lobbyWeaponTitle.enableWordWrapping = true;
            lobbyWeaponTitle.alignment = TextAlignmentOptions.MidlineLeft;
            lobbyWeaponTitle.margin = new Vector4(3f, 2f, 3f, 2f);
            heroName.transform.SetParent(plate, false);
        }

        BeachUILayout.Region(plate, new Vector2(0.22f, 0.035f), new Vector2(0.59f, 0.205f));
        BeachUILayout.Region(heroPortrait.rectTransform, new Vector2(0.21f, 0.23f), new Vector2(0.60f, 0.79f));
        BeachUILayout.Region(heroName.rectTransform, new Vector2(0.53f, 0.62f), new Vector2(0.965f, 0.91f));
        BeachUILayout.Region(lobbyWeaponTitle.rectTransform, new Vector2(0.53f, 0.13f), new Vector2(0.965f, 0.62f));
        heroName.text = hero.title;
        heroName.fontSize = heroName.fontSizeMax = 24;
        heroName.fontSizeMin = 18;
        heroName.enableAutoSizing = true;
        heroName.alignment = TextAlignmentOptions.MidlineLeft;
        heroName.margin = new Vector4(3f, 2f, 3f, 2f);
        lobbyWeaponArt.texture = artSource != null ? artSource.WeaponPicture(weapon) : null;
        lobbyWeaponArt.enabled = lobbyWeaponArt.texture != null;
        lobbyWeaponTitle.text = "<b>" + BeachWeaponCatalog.Title(weapon) + "</b>\n<size=73%>当前武器 · 已就绪</size>";
    }

    private void RenderCharacter()
    {
        var entry = characters.characters[selectedCharacter];
        bool owned = OwnsCharacter(selectedCharacter);
        var heading = characterPanel.transform.Find("Card/Title").GetComponent<TextMeshProUGUI>();
        heading.text = "角色收藏 / " + System.Array.FindAll(characters.characters, e => !e.Retired).Length;
        characterDetail.text = "<b>" + entry.title + "</b> · " + BeachCharacterAbilities.Get(entry.id).Title + "\n<size=82%>" + (!entry.Available ? "素材尚未就绪" : owned ? "已选用 · 返回大厅即可出击" : "预览角色 · " + CharacterCost(selectedCharacter) + " " + BeachEconomy.CharacterCurrency(selectedCharacter) + "永久解锁") + "</size>";
        unlockCharacter.interactable = entry.Available && !owned && BeachEconomy.CanBuyCharacter(progress, selectedCharacter);
        unlockCharacter.GetComponentInChildren<TextMeshProUGUI>().text = !entry.Available ? "素材未就绪" : owned ? "已选用" : CharacterCost(selectedCharacter) + " " + BeachEconomy.CharacterCurrency(selectedCharacter) + "解锁";
        for (int i = 0; i < characterButtons.Length && i < characters.characters.Length; i++)
        {
            var item = characters.characters[i];
            characterButtons[i].gameObject.SetActive(!item.Retired);
            if (item.Retired) continue;
            characterButtons[i].GetComponentInChildren<TextMeshProUGUI>().text = item.title + "\n<size=80%>" + BeachCharacterAbilities.CardSummary(item.id) + "\n" + (profile.selectedCharacter == item.id ? "当前角色" : OwnsCharacter(i) ? "已解锁" : CharacterCost(i) + " " + BeachEconomy.CharacterCurrency(i)) + "</size>";
            var portrait = characterButtons[i].transform.Find("Portrait");
            if (portrait != null)
            {
                portrait.GetComponent<UnityEngine.UI.Image>().sprite = item.portrait;
            }

            BeachUIVariant.State(characterButtons[i], !OwnsCharacter(i), profile.selectedCharacter == item.id);
        }

        if (characterButtons.Length > BeachCharacterCatalog.DefaultIndex)
        {
            characterButtons[BeachCharacterCatalog.DefaultIndex].transform.SetAsFirstSibling();
        }

        if (characterScroll != null)
        {
            var presentation = GetComponent<BeachShopPresentation>();
            characterScroll.Present(characters, characterButtons, selectedCharacter, profile.selectedCharacter, OwnsCharacter,
                startButton.image.sprite, presentation != null ? presentation.PaperButton : null);
        }
    }

    private void ClaimCharacter()
    {
        var entry = characters.characters[selectedCharacter];
        if (busy || !entry.Available) return;
        RequestPurchaseCharacter(selectedCharacter, success =>
        {
            RenderCharacter();
            Render();
        });
    }

    public void SelectCharacter(int index)
    {
        if (busy || index < 0 || index >= characters.characters.Length || characters.characters[index].Retired) return;
        selectedCharacter = index;
        if (OwnsCharacter(index))
        {
            PurchaseCharacter(index);
        }

        RenderCharacter();
        Render();
    }

    private void ClaimWeapon()
    {
        if (busy || !BeachEconomy.CanUpgrade(progress, CharacterId)) return;
        PurchaseUpgrade();
    }

    public static int CharacterCost(int index) => BeachEconomy.CharacterCost(index);

    public bool OwnsCharacter(int index) => index >= 0 && index < characters.characters.Length && characters.characters[index].Available && BeachEconomy.OwnsCharacter(progress, index);

    public void RequestPurchaseCharacter(int index, System.Action<bool> completed)
    {
        if (busy || CrystalConfirmationOpen || index < 0 || index >= characters.characters.Length || !characters.characters[index].Available)
        {
            return;
        }

        if (OwnsCharacter(index) || !BeachEconomy.CharacterUsesCrystals(index))
        {
            completed?.Invoke(PurchaseCharacter(index));
            return;
        }

        crystalConfirmation.Open(
            "永久解锁 " + characters.characters[index].title,
            CharacterCost(index),
            progress.Crystals,
            () => completed?.Invoke(PurchaseCharacter(index))
        );
    }

    public void RequestPurchaseWeapon(int index, System.Action<bool> completed)
    {
        if (busy || CrystalConfirmationOpen || index < 0 || index >= BeachWeaponCatalog.Count) return;
        if (BeachEconomy.OwnsWeapon(progress, index) || BeachWeaponCatalog.Cost(index) == 0)
        {
            completed?.Invoke(PurchaseWeapon(index));
            return;
        }

        crystalConfirmation.Open(
            "永久解锁 " + BeachWeaponCatalog.Title(index),
            BeachWeaponCatalog.Cost(index),
            progress.Crystals,
            () => completed?.Invoke(PurchaseWeapon(index))
        );
    }

    public bool PurchaseCharacter(int index)
    {
        if (busy || index < 0 || index >= characters.characters.Length || !characters.characters[index].Available) return false;
        if (!OwnsCharacter(index))
        {
            if (!progress.BuyCharacter(index, CharacterCost(index))) return false;
            if (!BeachProgressStore.Save(progress))
            {
                progress.CopyFrom(BeachProgressStore.Load());
                return false;
            }
        }

        string id = characters.characters[index].id;
        profile.selectedCharacter = id;
        bool saved = BeachProfileStore.Save(profile);
        if (saved && soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Collect);
        }

        Render();
        return saved;
    }

    public bool PurchaseWeapon(int index)
    {
        if (busy || !BeachWeaponCatalog.CanUse(CharacterId, index)) return false;
        if (BeachRuntimeCapabilities.DeveloperVersion)
        {
            bool selected = BeachEconomy.SelectWeapon(progress, index, CharacterId);
            if (selected)
            {
                Render();
            }

            return selected;
        }

        return CommitShop(p => p.OwnsWeapon(index) ? p.SelectWeapon(index) : p.BuyWeapon(index));
    }

    public bool PurchaseUpgrade()
    {
        return CommitShop(p => p.BuyMastery(BeachEconomy.SelectedWeapon(p, CharacterId)));
    }

    public bool CommitShop(System.Func<BeachProgress, bool> transaction)
    {
        if (busy) return false;
        var next = progress.Copy();
        if (!transaction(next) || !BeachProgressStore.Save(next)) return false;
        progress.CopyFrom(next);
        Render();
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Collect);
        }

        return true;
    }

    public void ConfirmShop(string title, int crystals, System.Action action)
    {
        if (!busy && !CrystalConfirmationOpen)
        {
            crystalConfirmation.Open(title, crystals, progress.Crystals, action);
        }
    }

    private void RequestAd(BeachRewardPlacement placement, string reward)
    {
        int token = rewards.TryBegin(placement, BeachRewardService.UtcDay);
        if (token == 0) return;
        BeachAdErrorText.Restore(adDetail);
        busy = true;
        BeachUITransition.Set(adPanel, true);
        adDetail.text = ads.NeedsConsent ? ads.ConsentNotice : reward + "\n自愿观看 · 随时可取消";
        simulateAd.GetComponentInChildren<TextMeshProUGUI>().text = ads.NeedsConsent ? "同意并观看" : "模拟完整观看";
        simulateAd.gameObject.SetActive(!Application.isEditor && (BeachRuntimeCapabilities.DesktopTesting || ads.NeedsConsent));
        Render();
        ads.Request(watched =>
        {
            busy = false;
            BeachUITransition.Set(adPanel, false);
            if (watched)
            {
                notice = rewards.Complete(token, true, BeachRewardService.UtcDay) ? "海晶 +1 · 已保存" : rewards.Status;
            }
            else
            {
                rewards.Complete(token, false, BeachRewardService.UtcDay);
                notice = string.IsNullOrEmpty(ads.LastError) ? "广告未完成，可稍后重试" : ads.LastError.Split('\n')[0];
                if (!string.IsNullOrEmpty(ads.LastError))
                {
                    // 手机保留完整失败详情，手动返回后才关闭；长消息可在原文字区域滚动。
                    busy = true;
                    BeachUITransition.Set(adPanel, true);
                    simulateAd.gameObject.SetActive(false);
                    BeachAdErrorText.Show(adDetail, ads.LastError);
                }
            }

            Render();
        });
    }

    public void SupportAuthor()
    {
        if (busy) return;
        BeachAdErrorText.Restore(adDetail);
        skipAd.GetComponentInChildren<TextMeshProUGUI>().text = "返回营地";
        var heading = adPanel.transform.Find("Card/Title")?.GetComponent<TextMeshProUGUI>();
        if (heading != null)
        {
            heading.text = "营地海晶奖励";
        }

        if (ads == null || !ads.CanShow)
        {
            busy = true;
            BeachUITransition.Set(adPanel, true);
            simulateAd.gameObject.SetActive(false);
            adDetail.text = "海晶 +1 · 每日最多 " + BeachRewardService.CampDailyLimit + " 次\n激励视频暂不可用，请稍后再来。\n不影响出击、金币和章节进度。";
            Render();
            return;
        }

        RequestAd(
            BeachRewardPlacement.CampCrystal,
            "海晶 +1 · 今日剩余 " + progress.CampRewardsRemaining(BeachRewardService.UtcDay) + "/" + BeachRewardService.CampDailyLimit
        );
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        exitDetail.text = "编辑器中不会关闭 Unity。\n请在游戏构建中测试退出。";
#elif UNITY_WEBGL
        exitDetail.text = "进度已保存，可以关闭游戏页面。";
#else
        Application.Quit();
#endif
    }

    private void CancelAd()
    {
        ads.Cancel();
        rewards.Cancel();
        BeachUITransition.Set(adPanel, false);
        busy = false;
        Render();
    }

    private void Launch()
    {
        if (busy) return;
        if (chapter > BeachRuntimeCapabilities.SelectableChapter(profile.unlockedChapter))
        {
            status.text = "通关上一章后解锁";
            return;
        }

        if (campaignUI != null)
        {
            campaignUI.ShowBriefing(chapter, () => LaunchChapter(false));
        }
        else
        {
            LaunchChapter(false);
        }
    }

    private void LaunchChapter(bool resume)
    {
        if (busy || chapter > BeachRuntimeCapabilities.SelectableChapter(profile.unlockedChapter)) return;
        bool accepted = sceneLoader != null ? sceneLoader.Launch(chapter, false) : BeachSceneFlow.Launch(chapter, false, false) != null;
        if (!accepted)
        {
            status.text = "请先选择章节";
            return;
        }

        BeachUITransition.Set(resumePanel, false);
        busy = true;
        Render();
        status.text = "正在前往海岸…";
    }

    private void LaunchTacticalPrototype()
    {
        if (busy) return;
        bool accepted = sceneLoader != null ? sceneLoader.Launch(6, false, true) : BeachSceneFlow.Launch(6, false, false, true) != null;
        if (!accepted) return;
        busy = true;
        Render();
        status.text = "正在前往港口…";
    }

    private void OnDisable()
    {
        if (ads != null)
        {
            ads.Cancel();
        }

        rewards?.Cancel();
    }
}
