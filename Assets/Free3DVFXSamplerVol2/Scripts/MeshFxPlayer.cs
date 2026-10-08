// MeshFxPlayer.cs - plays a 3D mesh effect.
//
// Ships with the pack. Each layer is a mesh with its own material instance and
// a handful of curves over the effect's normalised time: scale, spin, alpha,
// dissolve progress and texture scroll. Particle systems under the effect are
// played alongside. Everything is a function of time, so Evaluate(t) puts the
// effect in exactly the state it has at t - the capture uses that, and so can
// a buyer scrubbing an effect in the editor.
using System;
using UnityEngine;

[ExecuteAlways]
public class MeshFxPlayer : MonoBehaviour
{
    [Serializable]
    public class Layer
    {
        public Renderer renderer;
        [Tooltip("Seconds into the effect this layer starts, and how long it lasts.")]
        public float start = 0f, duration = 1f;
        public AnimationCurve scale = AnimationCurve.Linear(0, 1, 1, 1);
        [Tooltip("Scale multiplier per axis, applied on top of the scale curve.")]
        public Vector3 scaleAxes = Vector3.one;
        public AnimationCurve alpha = AnimationCurve.Linear(0, 1, 1, 1);
        public AnimationCurve progress = AnimationCurve.Constant(0, 1, 0);
        [Tooltip("Degrees around the local up axis over the layer's life.")]
        public AnimationCurve spin = AnimationCurve.Constant(0, 1, 0);
        [Tooltip("Surface texture scroll per second (xy), erosion scroll per second (zw).")]
        public Vector4 scrollSpeed = Vector4.zero;
        [HideInInspector] public Vector3 baseScale = Vector3.one;
        [HideInInspector] public Quaternion baseRotation = Quaternion.identity;
    }

    public float duration = 1f;
    public bool loop = false;
    public bool playOnEnable = true;
    [Tooltip("Plays a one-shot again this many seconds after it ends. 0 plays it once. The demo scene uses it.")]
    public float replayDelay = 0f;
    public Layer[] layers = new Layer[0];

    float time, idle;
    bool playing;
    ParticleSystem[] systems;
    MaterialPropertyBlock block;

    static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    static readonly int ProgressId = Shader.PropertyToID("_Progress");
    static readonly int ScrollId = Shader.PropertyToID("_ScrollOffset");

    void OnEnable()
    {
        systems = GetComponentsInChildren<ParticleSystem>(true);
        if (Application.isPlaying && playOnEnable) Play();
        else Evaluate(0f);
    }

    public void Play()
    {
        time = 0f;
        playing = true;
        if (systems == null) systems = GetComponentsInChildren<ParticleSystem>(true);
        foreach (var s in systems) { s.Clear(true); s.Play(true); }
        Evaluate(0f);
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        if (!playing)
        {
            if (replayDelay <= 0f) return;
            idle += Time.deltaTime;
            if (idle >= replayDelay) { idle = 0f; Play(); }
            return;
        }
        time += Time.deltaTime;
        if (time > duration)
        {
            if (loop) { time %= duration; }
            else { time = duration; playing = false; }
        }
        Evaluate(time);
    }

    /// Puts every layer in the state it has at t seconds. Particles are not
    /// stepped here; the capture simulates them itself, and in Play mode they
    /// run on their own clock.
    public void Evaluate(float t)
    {
        if (block == null) block = new MaterialPropertyBlock();
        foreach (var l in layers)
        {
            if (l.renderer == null) continue;
            float local = (t - l.start) / Mathf.Max(0.0001f, l.duration);
            bool alive = local >= 0f && local <= 1f;
            if (loop) { local = Mathf.Repeat(local, 1f); alive = t >= l.start; }
            l.renderer.enabled = alive;
            if (!alive) continue;

            var tr = l.renderer.transform;
            float s = l.scale.Evaluate(local);
            tr.localScale = Vector3.Scale(l.baseScale, l.scaleAxes) * s;
            tr.localRotation = l.baseRotation * Quaternion.Euler(0f, l.spin.Evaluate(local), 0f);

            float seconds = Mathf.Max(0f, t - l.start);
            l.renderer.GetPropertyBlock(block);
            block.SetFloat(AlphaId, Mathf.Clamp01(l.alpha.Evaluate(local)));
            block.SetFloat(ProgressId, Mathf.Clamp01(l.progress.Evaluate(local)));
            block.SetVector(ScrollId, l.scrollSpeed * seconds);
            l.renderer.SetPropertyBlock(block);
        }
    }
}
