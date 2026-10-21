using UnityEngine;

/// <summary>
/// Shared boss presentation. Locked attack shapes remain the only authority for damage.
/// </summary>
public sealed partial class BeachBossController
{
    private CameraFollow feedbackCamera;

    public static BeachVfx.Cue SkillEffect(BeachDragonSkill skill) => skill == BeachDragonSkill.Claw || skill == BeachDragonSkill.TailSweep ? BeachVfx.Cue.BossClaw : skill == BeachDragonSkill.HornRush ? BeachVfx.Cue.BossCharge : skill == BeachDragonSkill.LeapSlam ? BeachVfx.Cue.BossSlam : skill == BeachDragonSkill.Roar ? BeachVfx.Cue.BossRoar : skill == BeachDragonSkill.WingGust ? BeachVfx.Cue.BossGust : skill == BeachDragonSkill.Guard ? BeachVfx.Cue.BossGuard : skill == BeachDragonSkill.AirRain ? BeachVfx.Cue.BossRain : BeachVfx.Cue.BossBreath;

    public static BeachAudioCue SkillSound(BeachDragonSkill skill) => skill == BeachDragonSkill.Roar ? BeachAudioCue.BossRoar : skill == BeachDragonSkill.Claw || skill == BeachDragonSkill.TailSweep ? BeachAudioCue.BossClaw : skill == BeachDragonSkill.Guard ? BeachAudioCue.BossGuard : skill == BeachDragonSkill.LeapSlam || skill == BeachDragonSkill.AirRain ? BeachAudioCue.BossSlam : skill == BeachDragonSkill.HornRush || skill == BeachDragonSkill.WingGust ? BeachAudioCue.BossWind : BeachAudioCue.BossFire;

    private void BossFeedback(BeachDragonSkill skill, Vector3 point, Vector3 forward, float scale = 1f)
    {
        BeachVfx.PlayBoss(SkillEffect(skill), point + Vector3.up * 0.12f, forward, scale, transform);
        if (soundscape != null)
        {
            soundscape.Play(SkillSound(skill), point);
        }

        if (Application.isPlaying && player != null && (skill == BeachDragonSkill.LeapSlam || skill == BeachDragonSkill.Roar) && (player.position - point).sqrMagnitude < 16f * 16f)
        {
            if (feedbackCamera == null && Camera.main != null)
            {
                feedbackCamera = Camera.main.GetComponent<CameraFollow>();
            }

            if (feedbackCamera != null)
            {
                feedbackCamera.ApplyImpact();
            }
        }
    }

    private void DragonFeedback()
    {
        if (dragonSkill == BeachDragonSkill.AirRain) return;
        // Each locked impact owns its own feedback.
        if (dragonSkill == BeachDragonSkill.WingGust)
        {
            var across = Vector3.Cross(Vector3.up, dragonForward);
            // Keep the full five-metre safe lane free of particles and meshes.
            BossFeedback(dragonSkill, dragonTo - across * 7.25f, dragonForward);
            BossFeedback(dragonSkill, dragonTo + across * 7.25f, dragonForward);
            return;
        }

        var point = dragonSkill == BeachDragonSkill.LeapSlam ? dragonTo : dragonFrom;
        if (dragonSkill == BeachDragonSkill.Fireballs || dragonSkill == BeachDragonSkill.Breath)
        {
            point = dragonMouth != null ? dragonMouth.position : transform.position + Vector3.up * 2f;
        }

        BossFeedback(
            dragonSkill,
            point,
            dragonForward,
            dragonSkill == BeachDragonSkill.TailSweep ? 1.4f : dragonSkill == BeachDragonSkill.Fireballs ? 0.3f : 1f
        );
    }
}
