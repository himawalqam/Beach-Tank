using UnityEngine;

public sealed partial class BeachAudio
{
    private const string HighlightResources = "BeachCombat/Highlights/";
    private AudioSource highlightBed;
    private AudioSource announcer;
    private AudioClip[] announcements;
    private BeachHighlightCue musicTier;
    private BeachHighlightCue spokenTier;
    private BeachHighlightCue queuedAnnouncement;
    private float nextAnnouncement;
    private bool announcerPaused;

    private bool HighlightSpeaking => announcer != null && (announcer.isPlaying || announcerPaused);
    private float AnnouncementGain => spokenTier == BeachHighlightCue.TripleKill ? 0.50f : 0.44f;
    private bool CanAnnounce => isActiveAndEnabled && !departing
        && (!lastPhase.HasValue || lastPhase == BeachRunPhase.Combat);

    private void StartMusic()
    {
        // Both combat scenes use the same Beach Stage loop. Its drum stem shares the sample clock.
        bool combatMusic = music.clip.name == "Combat";
        if (combatMusic) LoadAnnouncements();
        var stem = combatMusic ? Resources.Load<AudioClip>(HighlightResources + "CombatDrums") : null;
        if (stem == null || stem.samples != music.clip.samples || stem.frequency != music.clip.frequency || !music.loop)
        {
            music.Play();
            return;
        }

        highlightBed = CreateHighlightVoice(32, music.outputAudioMixerGroup);
        highlightBed.clip = stem;
        highlightBed.loop = true;
        highlightBed.pitch = music.pitch;
        double start = AudioSettings.dspTime + 0.18;
        music.PlayScheduled(start);
        highlightBed.PlayScheduled(start);
    }

    private AudioSource CreateHighlightVoice(int priority, UnityEngine.Audio.AudioMixerGroup mixer)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.priority = priority;
        source.volume = 0f;
        source.outputAudioMixerGroup = mixer;
        return source;
    }

    public void SetHighlightMusic(BeachHighlightCue tier)
    {
        if (musicTier == tier) return;
        musicTier = tier;
        RefreshMusic(tier == BeachHighlightCue.None ? 0.9f : 0.42f);
    }

    public void AnnounceHighlight(BeachHighlightCue cue)
    {
        if (!Application.isPlaying || suspended || !CanAnnounce || effectsVolume <= 0f || cue == BeachHighlightCue.None)
            return;
        if (HighlightSpeaking)
        {
            if (cue > spokenTier && cue > queuedAnnouncement) queuedAnnouncement = cue;
            return;
        }

        if (Time.unscaledTime < nextAnnouncement && cue <= spokenTier) return;
        PlayAnnouncement(cue);
    }

    private void LoadAnnouncements()
    {
        if (announcements != null) return;
        announcements = new[]
        {
            null,
            Resources.Load<AudioClip>(HighlightResources + "Precision"),
            Resources.Load<AudioClip>(HighlightResources + "TripleKill"),
            Resources.Load<AudioClip>(HighlightResources + "Rampage")
        };
    }

    private void PlayAnnouncement(BeachHighlightCue cue)
    {
        LoadAnnouncements();
        var clip = announcements[(int)cue];
        if (clip == null) return;
        if (announcer == null) announcer = CreateHighlightVoice(24, null);
        announcer.clip = clip;
        spokenTier = cue;
        announcer.volume = AnnouncementGain * effectsVolume;
        announcer.Play();
        nextAnnouncement = Time.unscaledTime + clip.length + 0.35f;
        RefreshMusic(0.12f);
    }

    private void Update()
    {
        if (suspended || spokenTier == BeachHighlightCue.None || HighlightSpeaking) return;
        if (queuedAnnouncement != BeachHighlightCue.None && CanAnnounce && effectsVolume > 0f)
        {
            var cue = queuedAnnouncement;
            queuedAnnouncement = BeachHighlightCue.None;
            PlayAnnouncement(cue);
            if (HighlightSpeaking) return;
        }

        if (Time.unscaledTime < nextAnnouncement) return;
        spokenTier = BeachHighlightCue.None;
        RefreshMusic(0.28f);
    }

    public void ClearHighlight()
    {
        bool changed = spokenTier != BeachHighlightCue.None || musicTier != BeachHighlightCue.None;
        StopAnnouncement();
        musicTier = BeachHighlightCue.None;
        if (changed) RefreshMusic(0.35f);
    }

    private void StopAnnouncement()
    {
        if (announcer != null) announcer.Stop();
        announcerPaused = false;
        queuedAnnouncement = spokenTier = BeachHighlightCue.None;
        nextAnnouncement = 0f;
    }

    private void SuspendHighlightAudio(bool paused)
    {
        if (highlightBed != null)
        {
            if (paused) highlightBed.Pause();
            else highlightBed.UnPause();
        }

        if (announcer == null) return;
        if (paused)
        {
            announcerPaused = announcer.isPlaying;
            if (announcerPaused) announcer.Pause();
        }
        else if (announcerPaused)
        {
            announcer.UnPause();
            announcerPaused = false;
            nextAnnouncement = Time.unscaledTime + announcer.clip.length - announcer.time + 0.35f;
        }
    }
}
