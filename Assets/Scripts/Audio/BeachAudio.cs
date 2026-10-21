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
    BossGuard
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

        voiceGain = new float[voices.Length];
        pausedVoices = new bool[voices.Length];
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
            for (int cue = (int)BeachAudioCue.BossTell; cue < lookup.Length; cue++)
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
        bool important = cue == BeachAudioCue.UiClick || cue == BeachAudioCue.Collect || cue == BeachAudioCue.Upgrade || cue == BeachAudioCue.Victory || cue == BeachAudioCue.Defeat || cue == BeachAudioCue.PlayerHurt;
        int start = important ? 0 : 2;
        int end = important ? 2 : voices.Length;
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
        voice.transform.position = spatial ? position : transform.position;
        voice.pitch = cue >= BeachAudioCue.Shot0 && cue <= BeachAudioCue.Shot2 ? UnityEngine.Random.Range(0.96f, 1.04f) : 1f;
        voiceGain[selected] = sound.gain;
        voice.volume = sound.gain * effectsVolume;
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
