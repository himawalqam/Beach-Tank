using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// Kill progression and player abilities, composed onto the existing run controller.
/// </summary>
public sealed class BeachAdventure : MonoBehaviour
{
    [SerializeField]
    private TextMeshProUGUI progression;
    [SerializeField]
    private TextMeshProUGUI feedback;
    [SerializeField]
    private TextMeshProUGUI dashLabel;
    [SerializeField]
    private TextMeshProUGUI novaLabel;
    [SerializeField]
    private Image experienceFill;
    [SerializeField]
    private Button dashButton;
    [SerializeField]
    private Button novaButton;
    [SerializeField]
    private Image dashCooldown;
    [SerializeField]
    private Image novaCooldown;
    [SerializeField]
    private BeachAbilityHUD abilityHud;
    private BeachRunController owner;
    private BeachAudio soundscape;
    private PlayerController player;
    private PlayerCombat combat;
    private Health health;
    private PlayerInputRouter input;
    private float dashReady;
    private float novaReady;
    private float messageUntil;
    private float nextRefresh;
    private float baseHealth;
    private float dashDuration = 3.5f;
    private float novaDuration = 10f;
    private string dashTitle = "冲刺";
    private string novaTitle = "潮汐";
    private BeachCharacterAbilities.Definition ability;
    private BeachCharacterSkillRuntime skills;
    private BeachMarkTargeting markTargeting;
    private BeachLoadoutRuntime equipment;

    public BeachLoadoutRuntime Equipment => equipment;

    public BeachAbilityEnergy Energy { get; } = new BeachAbilityEnergy();

    public int SkillCost => ability != null ? ability.Cost : 20;

    public BeachCharacterSkill Skill => ability != null ? ability.Skill : BeachCharacterSkill.Pulse;

    public bool CanAimMark => Skill == BeachCharacterSkill.Mark && CanAct() && NovaRemaining <= 0f && Energy.CanSpend(false, SkillCost);

    public bool CanRefillEnergy(bool dash) => CanAct() && owner.CanRefillEnergy(dash);

    public void RequestEnergyRefill(bool dash) => owner.RequestEnergyRefill(dash);

    private int characterBonus;
    private BeachBuildCombat buildCombat;
    private bool pendingSave;
    private float nextSave;
    private Tween experienceMotion;
    private Tween feedbackMotion;
    private float lastExperience = -1f;
    private int displayedLevel = -1;
    private int displayedExperience = -1;

    public BeachAdventureModel Model { get; } = new BeachAdventureModel();

    public float DashRemaining => Mathf.Max(0f, dashReady - Time.time);

    public float NovaRemaining => Mathf.Max(0f, novaReady - Time.time);

    public void Configure(BeachRunController run, PlayerController avatar, PlayerCombat weapon, Health hp, PlayerInputRouter controls)
    {
        owner = run;
        player = avatar;
        combat = weapon;
        health = hp;
        input = controls;
        baseHealth = hp.MaxHealth;
        buildCombat = avatar.GetComponent<BeachBuildCombat>();
        if (buildCombat == null)
        {
            buildCombat = avatar.gameObject.AddComponent<BeachBuildCombat>();
        }

        buildCombat.Bind(run.Build, weapon, hp);
        weapon.BindBuild(buildCombat);
        soundscape = BeachAudio.FindInScene(this);
        var entry = run.Characters != null ? run.Characters.Find(run.CharacterId) : null;
        if (entry != null)
        {
            baseHealth *= entry.healthMultiplier;
            characterBonus = entry.bonusCoins;
            player.SetCharacterMovement(entry.movementMultiplier);
            combat.SetCharacterTraits(entry.reloadMultiplier, entry.recoilMultiplier);
        }

        ability = BeachCharacterAbilities.Get(run.CharacterId);
        novaTitle = ability.Title;
        novaDuration = ability.Cooldown;
        foreach (var label in new[] { dashLabel, novaLabel })
        {
            if (label != null)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Min(label.fontSizeMin, 22f, label.fontSize);
                label.enableAutoSizing = true;
                label.enableWordWrapping = false;
            }
        }

        skills = avatar.GetComponent<BeachCharacterSkillRuntime>();
        if (skills == null)
        {
            skills = avatar.gameObject.AddComponent<BeachCharacterSkillRuntime>();
        }

        skills.Configure(weapon, hp, ability);
        equipment = avatar.GetComponent<BeachLoadoutRuntime>();
        if (equipment == null)
        {
            equipment = avatar.gameObject.AddComponent<BeachLoadoutRuntime>();
        }

        equipment.Configure(run, avatar, weapon, hp);
        if (abilityHud != null)
        {
            abilityHud.Bind(this, dashButton, novaButton);
        }

        if (dashButton != null)
        {
            dashButton.onClick.RemoveListener(Dash);
            dashButton.onClick.AddListener(Dash);
        }

        markTargeting = GetComponent<BeachMarkTargeting>();
        if (Skill == BeachCharacterSkill.Mark && markTargeting == null)
        {
            markTargeting = gameObject.AddComponent<BeachMarkTargeting>();
        }

        if (markTargeting != null)
        {
            markTargeting.Configure(this, controls, weapon, skills, novaLabel);
        }

        if (novaButton != null)
        {
            novaButton.onClick.RemoveListener(Nova);
            var touch = novaButton.GetComponent<BeachTouchControl>();
            if (Skill == BeachCharacterSkill.Mark)
            {
                if (touch == null)
                {
                    touch = novaButton.gameObject.AddComponent<BeachTouchControl>();
                }

                touch.ConfigureMark(controls, markTargeting);
                touch.enabled = true;
            }
            else
            {
                if (touch != null && touch.Action == BeachTouchAction.Mark)
                {
                    touch.enabled = false;
                }

                novaButton.onClick.AddListener(Nova);
            }
        }
    }

    public void Begin()
    {
        CancelSkillTargeting();
        Model.Reset();
        dashReady = novaReady = 0f;
        Energy.Reset();
        skills.ClearWorld();
        combat.ClearCharacterSkills();
        if (equipment != null)
        {
            equipment.BeginChapter();
        }

        buildCombat.ResetRun();
        displayedLevel = displayedExperience = -1;
        pendingSave = false;
        nextSave = Time.unscaledTime + 4f;
        health.SetEncounterMaxHealth(baseHealth);
        combat.ConfigureAdventure(owner.EquippedWeapon, 1);
        Message(owner.Run.IsTacticalPrototype ? "取药送回救护站 · 指挥站与起重机均可跳过" : "冲刺与" + novaTitle + "已就绪 · 三阶段共用次数");
        Refresh();
    }

    public void RecordDefeat(bool boss) => RecordDefeat(boss, player != null ? player.transform.position : transform.position);

    public void RecordDefeat(bool boss, Vector3 position)
    {
        if (owner == null || owner.Run.Phase != BeachRunPhase.Combat || health.IsDead) return;
        if (buildCombat != null)
        {
            buildCombat.RecordDefeat(position);
        }

        int previous = Model.Level;
        int coins = Model.Defeat(boss, characterBonus > 0 && (Model.Kills + 1) % 5 == 0 ? characterBonus : 0);
        if (!owner.Run.IsTacticalPrototype)
        {
            owner.Run.AddKillReward(coins);
        }

        combat.AddReserveAmmo(boss ? 20 : 2);
        if (Model.Level > previous)
        {
            if (soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Upgrade);
            }

            Message("经验等级 Lv." + Model.Level + " · 构筑在阶段结束时选择");
            BeachAbilityRing.Create(player.transform.position, new Color(1f, 0.8f, 0.25f), 2.8f);
        }
        else
        {
            Message((boss ? "首领击破！" : "击杀！") + (owner.Run.IsTacticalPrototype ? "" : "  金币 +" + coins) + "  经验 +" + (boss ? 45 : 10));
        }

        Refresh();
    }

    public void RestoreProgress(BeachChapterCheckpoint checkpoint)
    {
        Model.Restore(checkpoint.level, checkpoint.experience);
        checkpoint.MigrateAbilityUsage();
        Energy.Restore(Energy.Dash, Energy.Skill, Energy.DashAdUsed, Energy.SkillAdUsed, checkpoint.dashUses, checkpoint.skillUses);
        if (checkpoint.resourceVersion == 1)
        {
            bool sameCharacter = checkpoint.characterId == owner.CharacterId;
            float maximum = sameCharacter ? checkpoint.playerMaxHealth : baseHealth;
            health.RestoreChapterHealth(maximum, Mathf.Min(maximum, checkpoint.playerHealth));
            Energy.Restore(
                checkpoint.dashEnergy,
                checkpoint.skillEnergy,
                checkpoint.dashAdUsed,
                checkpoint.skillAdUsed,
                checkpoint.dashUses,
                checkpoint.skillUses
            );
            dashReady = Time.time + checkpoint.dashRemaining;
            novaReady = Time.time + checkpoint.skillRemaining;
            if (sameCharacter)
            {
                health.GiveShield(checkpoint.shield, checkpoint.shieldRemaining);
                health.ReduceDamage(0.65f, checkpoint.reductionRemaining);
                combat.Overclock(checkpoint.overclockRemaining, ability.UnlimitedAmmo);
            }
        }

        combat.ConfigureAdventure(owner.EquippedWeapon, Model.Level);
        skills.EnsureBuffVisuals();
        Refresh();
    }

    public void CaptureResources(BeachChapterCheckpoint checkpoint)
    {
        checkpoint.abilityUsageVersion = 1;
        checkpoint.dashUses = Energy.DashUses;
        checkpoint.skillUses = Energy.SkillUses;
        checkpoint.dashEnergy = Energy.Dash;
        checkpoint.skillEnergy = Energy.Skill;
        checkpoint.dashAdUsed = Energy.DashAdUsed;
        checkpoint.skillAdUsed = Energy.SkillAdUsed;
        checkpoint.dashRemaining = DashRemaining;
        checkpoint.skillRemaining = NovaRemaining;
        checkpoint.overclockRemaining = combat.OverclockRemaining;
        checkpoint.shield = health.Shield;
        checkpoint.shieldRemaining = health.ShieldRemaining;
        checkpoint.reductionRemaining = health.ReductionRemaining;
    }

    public void EndStage()
    {
        CancelSkillTargeting();
        skills.ClearWorld();
        if (equipment != null)
        {
            equipment.ClearWorld();
        }
    }

    public void CancelSkillTargeting()
    {
        if (markTargeting != null)
        {
            markTargeting.Cancel();
        }
    }

    public void RestartAbilities()
    {
        Energy.Reset();
        dashReady = novaReady = 0f;
        Refresh();
    }

    public void Dash()
    {
        if (CanAct() && Energy.DashUsesRemaining == 0)
        {
            Message("本章冲刺次数已用尽");
            return;
        }

        if (!CanAct() || !owner.CanDash || DashRemaining > 0f || !Energy.CanSpend(true, BeachAbilityEnergy.DashCost) || !player.BeginDash())
        {
            return;
        }

        Energy.Spend(true, BeachAbilityEnergy.DashCost);
        dashReady = Time.time + dashDuration * (buildCombat.LowHealth ? 0.7f : 1f);
        buildCombat.Dash();
        if (equipment != null)
        {
            equipment.Dash();
        }

        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Dash);
        }

        BeachAbilityRing.Create(player.transform.position, new Color(0.25f, 0.9f, 1f), 1.1f);
        owner.SaveResourceCheckpoint();
    }

    public void Nova() => ActivateSkill(null);

    public bool ReleaseMark(Health target) => target != null && Skill == BeachCharacterSkill.Mark && ActivateSkill(target);

    private bool ActivateSkill(Health target)
    {
        if (CanAct() && Energy.SkillUsesRemaining == 0)
        {
            Message("本章角色技能次数已用尽");
            return false;
        }

        if (!CanAct() || NovaRemaining > 0f || !Energy.CanSpend(false, SkillCost)) return false;
        if (!skills.TryActivate(ability.Skill, target))
        {
            Message(skills.FailureMessage);
            return false;
        }

        Energy.Spend(false, SkillCost);
        novaReady = Time.time + novaDuration;
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Nova);
        }

        if (buildCombat.NovaProtection > 0f)
        {
            health.Protect(buildCombat.NovaProtection);
            for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var enemy = EnemyAI.ActiveEnemies[i];
                if (enemy != null && enemy.State != EnemyAI.AIState.Dead && (enemy.transform.position - player.transform.position).sqrMagnitude <= 36f)
                {
                    buildCombat.NovaHit(enemy.GetComponent<Health>());
                }
            }
        }

        Message(novaTitle);
        owner.SaveResourceCheckpoint();
        return true;
    }

    private bool CanAct() => owner != null && owner.Run.Phase == BeachRunPhase.Combat && input.GameplayEnabled && !health.IsDead && !player.IsStaggered && Time.timeScale > 0f;

    public void AwardObjectiveExperience(int amount)
    {
        Model.AddExperience(amount);
        Message("目标经验 +" + amount + " · Lv." + Model.Level);
        Refresh();
    }

    private void Update()
    {
        if (pendingSave && owner != null && Time.unscaledTime >= nextSave)
        {
            pendingSave = !BeachProgressStore.Save(owner.Progress);
            nextSave = Time.unscaledTime + 4f;
        }

        if (CanAct())
        {
            skills.Tick(Time.time);
            if (Input.GetKeyDown(KeyCode.Q))
            {
                Dash();
            }

            if (Skill != BeachCharacterSkill.Mark && Input.GetKeyDown(KeyCode.F))
            {
                Nova();
            }
        }

        if (Time.unscaledTime < nextRefresh || owner == null) return;
        nextRefresh = Time.unscaledTime + 0.1f;
        Refresh();
    }

    private void Refresh()
    {
        if (progression != null && (displayedLevel != Model.Level || displayedExperience != Model.Experience))
        {
            displayedLevel = Model.Level;
            displayedExperience = Model.Experience;
            progression.text = "Lv." + Model.Level + "   " + (Model.Level == 15 ? "MAX" : Model.Experience + " / " + Model.Needed + " XP");
        }

        float xp = Model.Level == 15 ? 1f : Model.Experience / (float)Model.Needed;
        if (experienceFill != null && Mathf.Abs(lastExperience - xp) > 0.0001f)
        {
            lastExperience = xp;
            experienceMotion?.Kill();
            experienceMotion = experienceFill.DOFillAmount(xp, 0.22f).SetUpdate(true).SetEase(Ease.OutQuad);
        }

        AbilityLabel(dashLabel, DashRemaining, dashTitle);
        AbilityLabel(novaLabel, NovaRemaining, novaTitle);
        if (dashCooldown != null)
        {
            dashCooldown.fillAmount = DashRemaining / dashDuration;
        }

        if (novaCooldown != null)
        {
            novaCooldown.fillAmount = NovaRemaining / novaDuration;
        }

        if (dashButton != null)
        {
            dashButton.interactable = CanAct() && owner.CanDash && DashRemaining <= 0 && Energy.CanSpend(true, BeachAbilityEnergy.DashCost);
        }

        if (novaButton != null)
        {
            novaButton.interactable = CanAct() && NovaRemaining <= 0 && Energy.CanSpend(false, SkillCost);
        }

        if (abilityHud != null)
        {
            abilityHud.Refresh();
        }

        if (feedback != null && Time.time > messageUntil)
        {
            feedback.text = "";
        }
    }

    private static void AbilityLabel(TextMeshProUGUI label, float remaining, string title)
    {
        if (label == null) return;
        string text = remaining > 0f ? remaining.ToString("0.0") + "s" : title;
        if (label.text != text)
        {
            label.text = text;
        }
    }

    private void Message(string text)
    {
        if (feedback != null)
        {
            feedbackMotion?.Kill();
            feedback.text = text;
            feedback.rectTransform.localScale = Vector3.one;
            var tint = feedback.color;
            tint.a = 0.35f;
            feedback.color = tint;
            feedbackMotion = feedback.DOFade(1f, 0.18f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        messageUntil = Time.time + 3f;
    }

    private void OnDisable()
    {
        CancelSkillTargeting();
        experienceMotion?.Kill();
        feedbackMotion?.Kill();
    }
}
