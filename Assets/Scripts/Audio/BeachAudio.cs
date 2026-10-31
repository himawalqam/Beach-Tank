using System;
using DG.Tweening;
using UnityEngine;

public enum BeachAudioCue
{
    UiClick,
    Collect,
    Upgrade,
    Victory,
    Defeat,
    Reload,
    Shot0,
    Shot1,
    Shot2,
    Dash,
    Nova,
    EnemyDeath,
    EnemyAttack,
    PlayerHurt,
    Hit,
    WorldHit,
    Jump,
    Landing,
    Step0,
    Step1,
    BossTell,
    BossRoar,
    BossClaw,
    BossSlam,
    BossWind,
    BossFire,
    BossGuard,
    Star1,
    Star2,
    Star3
}

/// <summary>
/// Scene-owned, bounded playback. All clips and voices are authored references.
/// </summary>
[DefaultExecutionOrder(-300)]
public sealed class BeachAudio : MonoBehaviour
{
    [Serializable]
    public sealed class Sound
    {
        public BeachAudioCue cue;
        public AudioClip clip;
        [Range(0, 1)]
        public float gain = 0.5f;
        public float cooldown;
    }

    private struct VoiceSettings
    {
        public float minDistance;
        public float maxDistance;
        public AudioRolloffMode rolloff;
        public int priority;
    }

    [SerializeField]
    private AudioSource music;
    [Tooltip("Play the existing scene BGM. Volume, fade and duck settings remain controlled by this soundscape.")]
    [SerializeField]
    private bool musicEnabled = true;

    public bool MusicEnabled => musicEnabled;

    [SerializeField]
    private AudioSource[] voices;
    [SerializeField]
    private Sound[] sounds;
    private float musicVolume = 0.55f;
    private float effectsVolume = 0.8f;
    private float duck = 1f;
    private bool departing;
    private bool suspended;
    private Tween musicFade;
    private Sound[] lookup;
    private float[] nextAllowed;
    private float[] voiceGain;
    private VoiceSettings[] voiceSettings;
    private bool[] pausedVoices;
    private BeachRunPhase? lastPhase;

    public float MusicVolume => musicVolume;

    public float EffectsVolume => effectsVolume;

    public static BeachAudio FindInScene(Component owner)
    {
        if (owner == null) return null;
        foreach (var root in owner.gameObject.scene.GetRootGameObjects())
        {
            var audio = root.GetComponent<BeachAudio>();
            if (audio != null) return audio;
        }

        return null;
    }

    private void Awake()
    {
        int count = Enum.GetValues(typeof(BeachAudioCue)).Length;
        lookup = new Sound[count];
        nextAllowed = new float[count];
        foreach (var sound in sounds)
        {
            if (sound != null && (int)sound.cue < count)
            {
                lookup[(int)sound.cue] = sound;
            }
        }

        for (int i = 0; i < 3; i++)
        {
            int key = (int)BeachAudioCue.Star1 + i;
            if (lookup[key] != null) continue;
            lookup[key] = new Sound {
                cue = (BeachAudioCue)key,
                clip = Resources.Load<AudioClip>("BeachRatings/Star" + (i + 1)),
                gain = 0.82f,
                cooldown = 0.1f
            };
        }

        voiceGain = new float[voices.Length];
        voiceSettings = new VoiceSettings[voices.Length];
        pausedVoices = new bool[voices.Length];
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] == null) continue;
            voiceSettings[i] = new VoiceSettings
            {
                minDistance = voices[i].minDistance,
                maxDistance = voices[i].maxDistance,
                rolloff = voices[i].rolloffMode,
                priority = voices[i].priority
            };
        }
    }

    private void Start()
    {
        if (!Application.isPlaying || !musicEnabled || music == null || music.clip == null) return;
        music.volume = 0f;
        music.Play();
        RefreshMusic(0.7f);
    }

    public void ApplySettings(BeachProfile profile)
    {
        if (profile != null)
        {
            SetVolumes(profile.musicVolume, profile.effectsVolume);
        }
    }

    public void SetVolumes(float background, float effects)
    {
        musicVolume = ClampVolume(background);
        effectsVolume = ClampVolume(effects);
        if (!Application.isPlaying) return;
        RefreshMusic(0.12f);
        if (voiceGain != null)
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null)
                {
                    voices[i].volume = voiceGain[i] * effectsVolume;
                }
            }
        }
    }

    private static float ClampVolume(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp01(value);

    public void SetPhase(BeachRunPhase phase)
    {
        if (lastPhase == phase) return;
        lastPhase = phase;
        duck = phase == BeachRunPhase.Combat ? 1f : 0.42f;
        if (phase != BeachRunPhase.Combat && voices != null)
        {
            for (int i = 2; i < voices.Length; i++)
            {
                if (voices[i] != null)
                {
                    voices[i].Stop();
                }
            }
        }

        RefreshMusic(0.35f);
        if (phase == BeachRunPhase.Victory)
        {
            Play(BeachAudioCue.Victory);
        }
        else if (phase == BeachRunPhase.Defeat)
        {
            Play(BeachAudioCue.Defeat);
        }
        else if (phase == BeachRunPhase.Upgrade)
        {
            Play(BeachAudioCue.Upgrade);
        }
    }

    public void FadeForSceneChange()
    {
        departing = true;
        RefreshMusic(0.22f);
    }

    private void RefreshMusic(float duration)
    {
        if (!Application.isPlaying || music == null) return;
        musicFade?.Kill();
        musicFade = music.DOFade(departing || !musicEnabled ? 0f : musicVolume * 0.42f * duck, duration).SetUpdate(true).SetLink(gameObject);
    }

    public void Play(BeachAudioCue cue) => Play(cue, Vector3.zero, false);

    public void Play(BeachAudioCue cue, Vector3 position) => Play(cue, position, true);

    public void StopBossCues()
    {
        if (voices == null || lookup == null) return;
        for (int i = 2; i < voices.Length; i++)
        {
            var voice = voices[i];
            if (voice == null || voice.clip == null) continue;
            for (int cue = (int)BeachAudioCue.BossTell; cue <= (int)BeachAudioCue.BossGuard; cue++)
            {
                if (lookup[cue] != null && lookup[cue].clip == voice.clip)
                {
                    voice.Stop();
                    break;
                }
            }
        }
    }

    private void Play(BeachAudioCue cue, Vector3 position, bool spatial)
    {
        if (!Application.isPlaying || suspended || !isActiveAndEnabled || effectsVolume <= 0f || lookup == null || voices.Length < 3)
        {
            return;
        }

        int key = (int)cue;
        if (key < 0 || key >= lookup.Length) return;
        var sound = lookup[key];
        if (sound == null || sound.clip == null || Time.unscaledTime < nextAllowed[key]) return;
        nextAllowed[key] = Time.unscaledTime + sound.cooldown;
        bool important = cue == BeachAudioCue.UiClick || cue == BeachAudioCue.Collect || cue == BeachAudioCue.Upgrade || cue == BeachAudioCue.Victory || cue == BeachAudioCue.Defeat || cue == BeachAudioCue.PlayerHurt || cue >= BeachAudioCue.Star1 && cue <= BeachAudioCue.Star3;
        bool boss = cue >= BeachAudioCue.BossTell && cue <= BeachAudioCue.BossGuard;
        // Keep the authored twelve-source cap: two UI/player, two boss, eight ordinary.
        // Tiny legacy pools still share their remaining gameplay sources.
        bool reserveBoss = voices.Length >= 5;
        int start = important ? 0 : (boss || !reserveBoss ? 2 : 4);
        int end = important ? 2 : (boss && reserveBoss ? 4 : voices.Length);
        int selected = -1;
        float leastRemaining = float.PositiveInfinity;
        for (int i = start; i < end; i++)
        {
            var candidate = voices[i];
            if (candidate == null) continue;
            if (!candidate.isPlaying)
            {
                selected = i;
                break;
            }

            float remaining = candidate.clip == null ? 0f : candidate.clip.length - candidate.time;
            if (remaining < leastRemaining)
            {
                selected = i;
                leastRemaining = remaining;
            }
        }

        if (selected < 0) return;
        var voice = voices[selected];
        voice.Stop();
        voice.clip = sound.clip;
        voice.spatialBlend = spatial ? 1f : 0f;
        var settings = voiceSettings[selected];
        // The listener follows the camera behind the player; a 28m ordinary fade
        // makes a boss attack nearly silent across its own combat arena.
        voice.minDistance = boss ? 12f : settings.minDistance;
        voice.maxDistance = boss ? 55f : settings.maxDistance;
        voice.rolloffMode = boss ? AudioRolloffMode.Linear : settings.rolloff;
        voice.priority = boss ? 48 : settings.priority;
        voice.transform.position = spatial ? position : transform.position;
        voice.pitch = cue >= BeachAudioCue.Shot0 && cue <= BeachAudioCue.Shot2 ? UnityEngine.Random.Range(0.96f, 1.04f) : 1f;
        float gain = sound.gain;
        // The tell, physical impacts and quiet guard asset need separate mix
        // correction; roar, wind and fire retain their authored levels.
        if (cue == BeachAudioCue.BossTell)
        {
            gain = Mathf.Max(gain, 0.5f);
        }
        else if (cue == BeachAudioCue.BossClaw || cue == BeachAudioCue.BossSlam)
        {
            gain = Mathf.Max(gain, 0.62f);
        }
        else if (cue == BeachAudioCue.BossGuard)
        {
            gain = Mathf.Max(gain, 0.95f);
        }

        voiceGain[selected] = gain;
        voice.volume = gain * effectsVolume;
        voice.Play();
    }

    private void Suspend(bool value)
    {
        if (suspended == value || voices == null || pausedVoices == null) return;
        suspended = value;
        if (music != null)
        {
            if (value)
            {
                music.Pause();
            }
            else
            {
                music.UnPause();
            }
        }

        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] == null) continue;
            if (value)
            {
                pausedVoices[i] = voices[i].isPlaying;
                if (pausedVoices[i])
                {
                    voices[i].Pause();
                }
            }
            else if (pausedVoices[i])
            {
                voices[i].UnPause();
                pausedVoices[i] = false;
            }
        }
    }

    private bool appPaused;
    private bool focusLost;

    private void OnApplicationPause(bool value)
    {
        appPaused = value;
        Suspend(appPaused || focusLost);
    }

    private void OnApplicationFocus(bool focused)
    {
        focusLost = !focused;
        Suspend(appPaused || focusLost);
    }

    private void OnDisable()
    {
        musicFade?.Kill();
        if (music != null)
        {
            music.Stop();
        }

        if (voices != null)
        {
            foreach (var source in voices)
            {
                if (source != null)
                {
                    source.Stop();
                }
            }
        }
    }
}
