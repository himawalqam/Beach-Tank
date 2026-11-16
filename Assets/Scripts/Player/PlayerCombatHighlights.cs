using UnityEngine;

public partial class PlayerCombat
{
    private readonly BeachHighlightState highlights = new BeachHighlightState();
    private BeachRunController highlightRun;
    private BeachHighlightPresentation highlightView;
    private BeachHighlightCue pendingHighlight;
    private BeachHighlightCue presentedHighlight;
    private BeachCombatImpact highlightImpact;
    private bool highlightDirty;

    public void BindHighlightRun(BeachRunController run) => highlightRun = run;

    private bool HighlightCombat => Application.isPlaying && ExoticWorldEnabled
        && (highlightRun == null || highlightRun.Run.Phase == BeachRunPhase.Combat
            && !highlightRun.IsFieldRestActive && !highlightRun.Run.IsShopTrial);

    private bool SteadyWeapon => HighlightCombat && highlights.IsSteady(Time.time);

    private void OnEnable()
    {
        if (health != null) health.OnTakeDamageEvent += RegisterHighlightPressure;
    }

    private void RegisterHighlightPressure(float amount)
    {
        if (amount <= 0f || health.CurrentHealth <= 0f || !HighlightCombat) return;
        highlights.TakeHit(Time.time);
        highlightDirty = true;
    }

    private void RecordHighlight(Health target, BeachCombatImpact impact, bool oneShot)
    {
        if (!HighlightCombat) return;
        var cue = highlights.Impact(Time.time, impact.Shot, target.IsDead, oneShot);
        highlightDirty = true;
        // Penetration and splash can award several kills synchronously. Play only the highest cue.
        if (cue > pendingHighlight)
        {
            pendingHighlight = cue;
            highlightImpact = impact;
        }
    }

    private void TickHighlights()
    {
        if (!HighlightCombat)
        {
            ResetHighlights();
            return;
        }

        var active = highlights.Active(Time.time);
        if (pendingHighlight != BeachHighlightCue.None)
        {
            var cue = pendingHighlight;
            pendingHighlight = BeachHighlightCue.None;
            PrepareHighlightView();
            highlightView.Pulse(cue, AimCamera);
            if (soundscape != null) soundscape.AnnounceHighlight(cue);
            BeachVfx.PlayCombat(BeachVfx.Cue.CombatShock, highlightImpact.Point, highlightImpact.Normal,
                cue == BeachHighlightCue.Rampage ? 1.55f : 0.95f, BeachHighlightPresentation.Tint(cue), BeachImpactLook.Elimination);
        }

        if (presentedHighlight != active)
        {
            presentedHighlight = active;
            if (soundscape != null) soundscape.SetHighlightMusic(active);
            if (highlightView != null) highlightView.SetTier(active);
        }
    }

    private void PrepareHighlightView()
    {
        if (highlightView != null) return;
        highlightView = gameObject.AddComponent<BeachHighlightPresentation>();
        highlightView.Prepare(AimCamera);
    }

    private void ResetHighlights()
    {
        if (!highlightDirty) return;
        highlightDirty = false;
        highlights.Reset();
        presentedHighlight = pendingHighlight = BeachHighlightCue.None;
        if (soundscape != null) soundscape.ClearHighlight();
        if (highlightView != null) highlightView.Clear();
    }
}
