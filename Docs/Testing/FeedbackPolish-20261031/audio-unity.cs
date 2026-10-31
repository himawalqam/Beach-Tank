// Read-only EditMode import/binding probe for root agent after its coordinated refresh.
// Does not play audio, enter PlayMode, open scenes, or save assets.
var report = new System.Text.StringBuilder();
int passed = 0;
System.Action<bool, string> check = (okay, label) => {
    if (!okay) throw new System.Exception("FAIL " + label);
    passed++;
    report.AppendLine("PASS " + label);
};
for (int i = 1; i <= 3; i++)
{
    var clip = UnityEngine.Resources.Load<UnityEngine.AudioClip>("BeachRatings/Star" + i);
    check(clip != null && clip.length <= 0.37f, "Star" + i + " imports and ends before next landing");
    check(clip.channels == 1 && clip.frequency == 44100, "Star" + i + " mono 44.1kHz");
    var data = new float[clip.samples * clip.channels];
    check(clip.GetData(data, 0), "Star" + i + " PCM readable");
    float peak = 0f;
    foreach (float sample in data) peak = UnityEngine.Mathf.Max(peak, UnityEngine.Mathf.Abs(sample));
    check(peak >= 0.75f && peak <= 0.90f, "Star" + i + " imported PCM retains measured headroom (peak=" + peak + ")");
}
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
foreach (var audio in UnityEngine.Object.FindObjectsOfType<BeachAudio>(true))
{
    var sources = (UnityEngine.AudioSource[])typeof(BeachAudio).GetField("voices", flags).GetValue(audio);
    var sounds = (BeachAudio.Sound[])typeof(BeachAudio).GetField("sounds", flags).GetValue(audio);
    check(sources != null && sources.Length == 12, audio.name + " retains twelve authored voices");
    for (int i = 0; i < sources.Length; i++) check(sources[i] != null, "Authored voice " + i + " bound");
    for (int key = (int)BeachAudioCue.BossTell; key <= (int)BeachAudioCue.BossGuard; key++)
    {
        int found = 0;
        foreach (var sound in sounds)
        {
            if (sound != null && (int)sound.cue == key && sound.clip != null && sound.gain > 0f)
            {
                found++;
                var pcm = new float[sound.clip.samples * sound.clip.channels];
                check(sound.clip.GetData(pcm, 0), sound.cue + " imported PCM readable");
                double squareSum = 0;
                float peak = 0f;
                foreach (float sample in pcm)
                {
                    squareSum += sample * sample;
                    peak = UnityEngine.Mathf.Max(peak, UnityEngine.Mathf.Abs(sample));
                }
                float gain = sound.cue == BeachAudioCue.BossTell ? UnityEngine.Mathf.Max(sound.gain, .5f)
                    : sound.cue == BeachAudioCue.BossClaw || sound.cue == BeachAudioCue.BossSlam ? UnityEngine.Mathf.Max(sound.gain, .62f)
                    : sound.cue == BeachAudioCue.BossGuard ? UnityEngine.Mathf.Max(sound.gain, .95f) : sound.gain;
                double rms = System.Math.Sqrt(squareSum / pcm.Length);
                report.AppendLine(sound.cue + " imported RMS=" + (20 * System.Math.Log10(rms)).ToString("F2")
                    + "dBFS peak=" + (20 * System.Math.Log10(peak)).ToString("F2")
                    + "dBFS; close@effects.8 RMS=" + (20 * System.Math.Log10(rms * gain * .8)).ToString("F2")
                    + "dBFS peak=" + (20 * System.Math.Log10(peak * gain * .8)).ToString("F2") + "dBFS");
            }
        }
        check(found == 1, ((BeachAudioCue)key) + " exactly one authored playable clip");
    }
}
report.AppendLine(passed + " import/binding checks passed; playback, speaker mix and live attenuation require gameplay listening.");
return report.ToString();
