public enum BeachHighlightCue
{
    None,
    Precision,
    TripleKill,
    Rampage
}

/// <summary>Per-player momentum. Input times are scaled combat time.</summary>
public sealed class BeachHighlightState
{
    private const float KillGap = 3f;
    private const float HitGap = 0.8f;
    private const float PressureWindow = 3.25f;
    private float lastKill = float.NegativeInfinity;
    private float lastHit = float.NegativeInfinity;
    private float pressureStart = float.NegativeInfinity;
    private float steadyUntil;
    private float highlightUntil;
    private float precisionReady;
    private int kills;
    private int hits;
    private int pressure;
    private readonly int[] recentShots = new int[12];
    private int nextShot;
    private BeachHighlightCue highlight;

    public BeachHighlightCue Active(float now) => now < highlightUntil ? highlight : BeachHighlightCue.None;
    public bool IsSteady(float now) => now < steadyUntil || Active(now) != BeachHighlightCue.None;

    public BeachHighlightCue Impact(float now, int shot, bool lethal, bool fullChargeOneShot)
    {
        RecordShot(now, shot);
        if (!lethal) return BeachHighlightCue.None;

        if (now - lastKill > KillGap) kills = 0;
        lastKill = now;
        if (kills < 6) kills++;
        if (kills == 5) return StartHighlight(now, BeachHighlightCue.Rampage, 6.25f);
        if (kills == 3) return StartHighlight(now, BeachHighlightCue.TripleKill, 3.6f);
        if (fullChargeOneShot && now >= precisionReady && Active(now) == BeachHighlightCue.None)
        {
            precisionReady = now + 8f;
            return StartHighlight(now, BeachHighlightCue.Precision, 2.6f);
        }

        return BeachHighlightCue.None;
    }

    public void TakeHit(float now)
    {
        if (now - pressureStart > PressureWindow)
        {
            pressureStart = now;
            pressure = 0;
        }

        if (pressure < 3 && ++pressure == 3)
            steadyUntil = System.Math.Max(steadyUntil, now + 2f);
    }

    private void RecordShot(float now, int shot)
    {
        if (shot == 0) return;
        for (int i = 0; i < recentShots.Length; i++)
            if (recentShots[i] == shot) return;

        recentShots[nextShot] = shot;
        nextShot = (nextShot + 1) % recentShots.Length;
        if (now - lastHit > HitGap) hits = 0;
        lastHit = now;
        if (++hits >= 4)
        {
            steadyUntil = System.Math.Max(steadyUntil, now + 1.65f);
            hits = 0;
        }
    }

    private BeachHighlightCue StartHighlight(float now, BeachHighlightCue cue, float duration)
    {
        if (Active(now) > cue) return BeachHighlightCue.None;
        highlight = cue;
        highlightUntil = now + duration;
        return cue;
    }

    public void Reset()
    {
        lastKill = lastHit = pressureStart = float.NegativeInfinity;
        steadyUntil = highlightUntil = precisionReady = 0f;
        kills = hits = pressure = nextShot = 0;
        highlight = BeachHighlightCue.None;
        System.Array.Clear(recentShots, 0, recentShots.Length);
    }
}
