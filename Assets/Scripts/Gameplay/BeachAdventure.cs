using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>Kill progression and player abilities, composed onto the existing run controller.</summary>
public sealed class BeachAdventure : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI progression, feedback, dashLabel, novaLabel;
    [SerializeField] private Image experienceFill;
    [SerializeField] private Button dashButton, novaButton;
    [SerializeField] private Image dashCooldown, novaCooldown;
    private BeachRunController owner;
    private BeachAudio soundscape;
    private PlayerController player;
    private PlayerCombat combat;
    private Health health;
    private PlayerInputRouter input;
    private float dashReady, novaReady, messageUntil, nextRefresh;
    private float baseHealth;
    private float dashDuration = 3.5f, novaDuration = 10f;
    private float novaRadius = 8f, novaDamageMultiplier = 1f, novaProtection = 0.4f;
    private string dashTitle = "冲刺", novaTitle = "潮汐";
    private int characterBonus;
    private BeachBuildCombat buildCombat;
    private bool pendingSave;
    private float nextSave;
    private Tween experienceMotion, feedbackMotion;
    private float lastExperience = -1f;
    private int displayedLevel = -1, displayedExperience = -1;
    private int displayedDash = -2, displayedNova = -2;
    public BeachAdventureModel Model { get; } = new BeachAdventureModel();
    public float DashRemaining => Mathf.Max(0f, dashReady - Time.time);
    public float NovaRemaining => Mathf.Max(0f, novaReady - Time.time);
    public void Configure(BeachRunController run, PlayerController avatar, PlayerCombat weapon, Health hp, PlayerInputRouter controls)
    {
        owner = run; player = avatar; combat = weapon; health = hp; input = controls; baseHealth = hp.MaxHealth;
        buildCombat = avatar.GetComponent<BeachBuildCombat>();
        if (buildCombat == null) buildCombat = avatar.gameObject.AddComponent<BeachBuildCombat>();
        buildCombat.Bind(run.Build, weapon, hp); weapon.BindBuild(buildCombat);
        displayedDash = displayedNova = -2;
        soundscape = BeachAudio.FindInScene(this);
        var entry = run.Characters != null ? run.Characters.Find(run.CharacterId) : null;
        if (entry != null)
        {
            baseHealth *= entry.healthMultiplier; dashDuration = entry.dashCooldown; novaDuration = entry.novaCooldown;
            novaRadius = Mathf.Clamp(entry.novaRadius, 1f, 12f); novaDamageMultiplier = Mathf.Clamp(entry.novaDamageMultiplier, 0.5f, 1.5f);
            novaProtection = Mathf.Clamp(entry.novaProtection, 0f, 2f); dashTitle = entry.dashTitle; novaTitle = entry.novaTitle;
            characterBonus = entry.bonusCoins; player.SetCharacterMovement(entry.movementMultiplier);
            combat.SetCharacterTraits(entry.reloadMultiplier, entry.recoilMultiplier);
        }
        if (dashButton != null) dashButton.onClick.AddListener(Dash);
        if (novaButton != null) novaButton.onClick.AddListener(Nova);
    }
    public void Begin()
    {
        Model.Reset(); dashReady = novaReady = 0f;
        buildCombat.ResetRun();
        displayedLevel = displayedExperience = -1; displayedDash = displayedNova = -2;
        pendingSave = false; nextSave = Time.unscaledTime + 4f;
        health.SetEncounterMaxHealth(baseHealth);
        combat.ConfigureAdventure(owner.Progress.SelectedWeapon, 1);
        Message("击败敌人获得经验和金币 · 右下方释放冲刺与潮汐技能"); Refresh();
    }
    public void RecordDefeat(bool boss)
    {
        if (owner == null || owner.Run.Phase != BeachRunPhase.Combat || health.IsDead) return;
        int previous = Model.Level;
        int coins = Model.Defeat(boss, characterBonus > 0 && (Model.Kills + 1) % 5 == 0 ? characterBonus : 0);
        owner.Progress.AddCoins(coins); owner.Run.AddKillReward(coins);
        pendingSave = true;
        combat.AddReserveAmmo(boss ? 20 : 2);
        if (Model.Level > previous)
        {
            if (soundscape != null) soundscape.Play(BeachAudioCue.Upgrade);
            owner.QueueLevelBuilds(previous, Model.Level);
            Message("升级 Lv." + Model.Level + "！  准备选择本局构筑");
            BeachAbilityRing.Create(player.transform.position, new Color(1f, 0.8f, 0.25f), 2.8f);
        }
        else Message((boss ? "首领击破！" : "击杀！") + "  金币 +" + coins + "  经验 +" + (boss ? 45 : 10));
        Refresh();
    }
    public void RestoreProgress(BeachChapterCheckpoint checkpoint)
    {
        Model.Restore(checkpoint.level, checkpoint.experience);
        health.SetEncounterMaxHealth(baseHealth);
        combat.ConfigureAdventure(owner.Progress.SelectedWeapon, Model.Level); Refresh();
    }
    public void Dash()
    {
        if (!CanAct() || !owner.CanDash || DashRemaining > 0f || !player.BeginDash()) return;
        dashReady = Time.time + dashDuration * (buildCombat.LowHealth ? .7f : 1f);
        buildCombat.Dash();
        if (soundscape != null) soundscape.Play(BeachAudioCue.Dash);
        BeachAbilityRing.Create(player.transform.position, new Color(0.25f, 0.9f, 1f), 1.1f);
    }
    public void Nova()
    {
        if (!CanAct() || NovaRemaining > 0f) return;
        novaReady = Time.time + novaDuration;
        if (soundscape != null) soundscape.Play(BeachAudioCue.Nova);
        var enemies = EnemyAI.ActiveEnemies;
        int hits = 0;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var enemy = enemies[i]; if (enemy == null || enemy.State == EnemyAI.AIState.Dead) continue;
            if ((enemy.transform.position - player.transform.position).sqrMagnitude > novaRadius * novaRadius) continue;
            var enemyHealth = enemy.GetComponent<Health>();
            var boss=enemy.GetComponent<BeachBossController>();if(boss!=null)boss.BreakArmor();
            enemyHealth.TakeDamage(45f * novaDamageMultiplier); buildCombat.NovaHit(enemyHealth); hits++;
        }
        health.Protect(Mathf.Max(novaProtection, buildCombat.NovaProtection));
        BeachAbilityRing.Create(player.transform.position, new Color(0.1f, 0.8f, 1f), novaRadius);
        Message(novaTitle + "爆发 · 命中 " + hits + " 个敌人");
    }
    private bool CanAct() => owner != null && owner.Run.Phase == BeachRunPhase.Combat && input.GameplayEnabled && !health.IsDead && Time.timeScale > 0f;
    public void AwardObjectiveExperience(int amount)
    {
        int previous = Model.Level; Model.AddExperience(amount); owner.QueueLevelBuilds(previous, Model.Level);
        Message("目标经验 +" + amount + " · Lv." + Model.Level); Refresh();
    }
    private void Update()
    {
        if (pendingSave && owner != null && Time.unscaledTime >= nextSave)
        { pendingSave = !BeachProgressStore.Save(owner.Progress); nextSave = Time.unscaledTime + 4f; }
        if (CanAct()) { if (Input.GetKeyDown(KeyCode.Q)) Dash(); if (Input.GetKeyDown(KeyCode.F)) Nova(); }
        if (Time.unscaledTime < nextRefresh || owner == null) return;
        nextRefresh = Time.unscaledTime + 0.1f; Refresh();
    }
    private void Refresh()
    {
        if (progression != null && (displayedLevel != Model.Level || displayedExperience != Model.Experience))
        {
            displayedLevel = Model.Level; displayedExperience = Model.Experience;
            progression.text = "Lv." + Model.Level + "   " + (Model.Level == 15 ? "MAX" : Model.Experience + " / " + Model.Needed + " XP");
        }
        float xp = Model.Level == 15 ? 1f : Model.Experience / (float)Model.Needed;
        if (experienceFill != null && Mathf.Abs(lastExperience - xp) > 0.0001f)
        {
            lastExperience = xp; experienceMotion?.Kill();
            experienceMotion = experienceFill.DOFillAmount(xp, 0.22f).SetUpdate(true).SetEase(Ease.OutQuad);
        }
        CooldownLabel(dashLabel, DashRemaining, dashTitle, ref displayedDash);
        CooldownLabel(novaLabel, NovaRemaining, novaTitle, ref displayedNova);
        if (dashCooldown != null) dashCooldown.fillAmount = DashRemaining / dashDuration;
        if (novaCooldown != null) novaCooldown.fillAmount = NovaRemaining / novaDuration;
        if (dashButton != null) dashButton.interactable = CanAct() && owner.CanDash && DashRemaining <= 0;
        if (novaButton != null) novaButton.interactable = CanAct() && NovaRemaining <= 0;
        if (feedback != null && Time.time > messageUntil) feedback.text = "";
    }
    private static void CooldownLabel(TextMeshProUGUI label, float remaining, string title, ref int displayed)
    {
        if (label == null) return;
        int tenth = remaining > 0f ? Mathf.RoundToInt(remaining * 10f) : -1;
        if (displayed == tenth && label.text.Length > 0) return;
        displayed = tenth; label.text = remaining > 0f ? remaining.ToString("0.0") : title;
    }
    private void Message(string text)
    {
        if (feedback != null)
        {
            feedbackMotion?.Kill(); feedback.text = text;
            feedback.rectTransform.localScale = Vector3.one;
            var tint = feedback.color; tint.a = .35f; feedback.color = tint;
            feedbackMotion = feedback.DOFade(1f, .18f).SetEase(Ease.OutQuad).SetUpdate(true);
        }
        messageUntil = Time.time + 3f;
    }
    private void OnDisable() { experienceMotion?.Kill(); feedbackMotion?.Kill(); }
}
