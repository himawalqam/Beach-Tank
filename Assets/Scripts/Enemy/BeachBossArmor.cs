using UnityEngine;

/// <summary>
/// Three health thresholds open timed stun windows; each recovery restores the original armor.
/// </summary>
public sealed partial class BeachBossController
{
    public const float ArmorStunDuration = 4f;
    public const float ClosedArmorFactor = 0.4f;

    public bool UsesHealthArmor => EncounterChapter == 4;

    public int ArmorBreaks { get; private set; }

    public bool ArmorStunned => armorStunActive;

    public float ArmorStunRemaining => armorStunRemaining;

    public bool OwnsCombat => ArmorStunned || DragonActionActive || OwnsTacticalMovement || Telegraphing
        || rushing || Time.time < variantRecover;

    private float armorStunRemaining;
    private float armorPreviousHealth = 1f;
    private float armorAnimatorSpeed = 1f;
    private float armorFallDuration;
    private int armorStunPose;
    private bool armorPoseHeld;
    private bool armorStunActive;

    public string ArmorStatus => "破甲 " + ArmorBreaks + "/3";

    private string ArmorHint => ArmorStunned ? "破甲眩晕 · " + armorStunRemaining.ToString("0.0") + " 秒" : ArmorBreaks == 3 ? "鳞甲闭合" : ArmorStatus + " · 鳞甲闭合";

    private void BindHealthArmor()
    {
        if (Health == null) return;
        Health.OnHealthChanged -= OnArmorHealthChanged;
        Health.OnHealthChanged += OnArmorHealthChanged;
    }

    private void OnEnable()
    {
        BindHealthArmor();
        if (Health != null && !Health.IsDead && !ArmorStunned)
        {
            DragonPose("Idle");
        }
    }

    private void OnArmorHealthChanged(float fraction)
    {
        ObserveTacticalDamage(fraction);
        if (!UsesHealthArmor || float.IsNaN(fraction)) return;
        bool damaged = fraction < armorPreviousHealth;
        armorPreviousHealth = fraction;
        if (fraction <= 0f)
        {
            EndArmorStun(false);
            return;
        }

        if (!damaged || ArmorStunned || ArmorBreaks >= 3 || fraction > 0.75f - ArmorBreaks * 0.25f + 0.00001f) return;
        ArmorBreaks++;
        CancelPulse();
        armorStunRemaining = ArmorStunDuration;
        armorPoseHeld = false;
        armorStunActive = true;
        if (armorArc != null)
        {
            armorArc.enabled = false;
        }

        LockBossFacing(transform.forward);
        if (combat != null)
        {
            combat.BossActionStop();
        }

        if (dragonAnimator != null && dragonAnimator.isActiveAndEnabled && dragonAnimator.runtimeAnimatorController != null)
        {
            armorAnimatorSpeed = dragonAnimator.speed;
            string pose = dragonAnimator.HasState(0, Animator.StringToHash("Stun")) ? "Stun" : "Die";
            armorStunPose = Animator.StringToHash(pose);
            if (dragonAnimator.HasState(0, armorStunPose))
            {
                armorFallDuration = 1.9f;
                foreach (var clip in dragonAnimator.runtimeAnimatorController.animationClips)
                {
                    if (string.Equals(clip.name, pose, System.StringComparison.OrdinalIgnoreCase))
                    {
                        armorFallDuration = Mathf.Min(ArmorStunDuration - 0.5f, clip.length);
                    }
                }

                dragonAnimator.speed = 0f;
                SampleArmorPose(0f);
            }
            else
            {
                armorStunPose = 0;
            }
        }

        BeachVfx.Play(BeachVfx.Cue.PowderBlast, transform.position + Vector3.up);
        BeachAbilityRing.Create(transform.position, new Color(1f, 0.75f, 0.25f), 3f);
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Nova, transform.position);
        }
    }

    private void SampleArmorPose(float normalized)
    {
        if (armorStunPose == 0 || dragonAnimator == null || !dragonAnimator.isActiveAndEnabled) return;
        dragonAnimator.Play(armorStunPose, 0, Mathf.Min(0.999f, normalized));
        dragonAnimator.Update(0f);
    }

    private bool TickArmorStun(float delta)
    {
        if (!ArmorStunned) return false;
        RefreshBossFacing();
        armorStunRemaining = Mathf.Max(0f, armorStunRemaining - delta);
        if (!armorPoseHeld)
        {
            float progress = (ArmorStunDuration - armorStunRemaining) / Mathf.Max(0.01f, armorFallDuration);
            SampleArmorPose(progress);
            armorPoseHeld = progress >= 1f;
        }

        if (armorStunRemaining <= 0f)
        {
            EndArmorStun(true);
        }

        return true;
    }

    private void EndArmorStun(bool recover)
    {
        bool wasStunned = armorStunActive;
        armorStunRemaining = 0f;
        armorStunActive = false;
        if (!wasStunned) return;
        if (dragonAnimator != null)
        {
            dragonAnimator.speed = armorAnimatorSpeed;
        }

        armorStunPose = 0;
        armorPoseHeld = false;
        RestoreBossFacing();
        if (armorArc != null)
        {
            armorArc.enabled = ArmorClosed && Health != null && Health.CurrentHealth > 0f;
        }

        if (recover && Health != null && !Health.IsDead && Health.CurrentHealth > 0f)
        {
            DragonPose("Idle");
            nextPulse = Mathf.Max(nextPulse, Time.time + 1f);
        }
    }
}
