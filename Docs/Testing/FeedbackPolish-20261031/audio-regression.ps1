# Runs the real BeachAudio.cs against a deterministic engine surface.
# This validates routing/settings/lifecycle logic, not Unity playback.
$ErrorActionPreference = 'Stop'
$stubs = @'
namespace UnityEngine
{
    public class Object { }
    public class Component : Object { public GameObject gameObject = new GameObject(); public Transform transform { get { return gameObject.transform; } } }
    public class MonoBehaviour : Component { public bool isActiveAndEnabled = true; }
    public class GameObject { public Transform transform = new Transform(); public Scene scene = new Scene(); public T GetComponent<T>() { return default(T); } }
    public class Scene { public GameObject[] GetRootGameObjects() { return new GameObject[0]; } }
    public class Transform { public Vector3 position; }
    public struct Vector3 { public float x, y, z; public Vector3(float a,float b,float c) { x=a;y=b;z=c; } public static Vector3 zero { get { return new Vector3(); } } }
    public class AudioClip { public string name; public float length = 2f; }
    public enum AudioRolloffMode { Logarithmic, Linear, Custom }
    public class AudioSource : Component
    {
        public AudioClip clip; public bool isPlaying; public float volume, spatialBlend, pitch, time;
        public float minDistance = 4, maxDistance = 28; public int priority = 80;
        public AudioRolloffMode rolloffMode = AudioRolloffMode.Linear;
        private bool paused;
        public void Stop() { isPlaying=false; paused=false; time=0; }
        public void Play() { isPlaying=true; paused=false; time=0; }
        public void Pause() { paused=isPlaying;isPlaying=false; }
        public void UnPause() { isPlaying=paused;paused=false; }
    }
    public class SerializeField : Attribute { }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    public class RangeAttribute : Attribute { public RangeAttribute(float a,float b) { } }
    public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int i) { } }
    public static class Resources { public static T Load<T>(string s) where T : new() { return new T(); } }
    public static class Application { public static bool isPlaying = true; }
    public static class Time { public static float unscaledTime = 100; }
    public static class Random { public static float Range(float a,float b) { return (a+b)/2; } }
    public static class Mathf { public static float Clamp01(float f) { return Math.Min(1,Math.Max(0,f)); } public static float Max(float a,float b) { return Math.Max(a,b); } }
}
namespace DG.Tweening
{
    public class Tween { public void Kill() { } public Tween SetUpdate(bool b) { return this; } public Tween SetLink(UnityEngine.GameObject g) { return this; } }
    public static class AudioTween { public static Tween DOFade(this UnityEngine.AudioSource s,float to,float duration) { s.volume=to;return new Tween(); } }
}
public enum BeachRunPhase { Combat, Victory, Defeat, Upgrade }
public class BeachProfile { public float musicVolume, effectsVolume; }
'@
$checks = @'
public static class BeachAudioRegression
{
    static int passed, failed;
    static System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    static void Call(BeachAudio a,string method,object arg) { typeof(BeachAudio).GetMethod(method,flags).Invoke(a,new object[]{arg}); }
    static void Set(BeachAudio a,string field,object val) { typeof(BeachAudio).GetField(field,flags).SetValue(a,val); }
    static UnityEngine.AudioSource[] Sources(BeachAudio a) { return (UnityEngine.AudioSource[])typeof(BeachAudio).GetField("voices",flags).GetValue(a); }
    static BeachAudio New(int count=12)
    {
        var a=new BeachAudio();var voices=new UnityEngine.AudioSource[count];for(int i=0;i<count;i++) voices[i]=new UnityEngine.AudioSource();
        var sounds=new BeachAudio.Sound[27];for(int i=0;i<sounds.Length;i++) sounds[i]=new BeachAudio.Sound{cue=(BeachAudioCue)i,clip=new UnityEngine.AudioClip{name=((BeachAudioCue)i).ToString()},gain=.42f,cooldown=0};
        sounds[(int)BeachAudioCue.BossTell].gain=.22f;sounds[(int)BeachAudioCue.BossRoar].gain=.38f;
        Set(a,"voices",voices);Set(a,"sounds",sounds);typeof(BeachAudio).GetMethod("Awake",flags).Invoke(a,null);UnityEngine.Time.unscaledTime+=10;return a;
    }
    static bool Has(BeachAudio a,BeachAudioCue cue) { foreach(var s in Sources(a)) if(s.isPlaying&&s.clip!=null&&s.clip.name==cue.ToString())return true;return false; }
    static void Check(string n,bool okay) { if(okay)passed++;else failed++;Console.WriteLine((okay?"PASS ":"FAIL ")+n); }
    public static int Run()
    {
        var a=New();a.Play(BeachAudioCue.BossRoar,new UnityEngine.Vector3(0,0,25));
        for(int i=0;i<24;i++){a.Play(BeachAudioCue.Shot0);a.Play(BeachAudioCue.Hit,new UnityEngine.Vector3());}
        Check("Boss roar survives saturated ordinary shots and hits",Has(a,BeachAudioCue.BossRoar));
        var b=New();b.Play(BeachAudioCue.BossSlam,new UnityEngine.Vector3(0,0,25));UnityEngine.AudioSource boss=null;
        foreach(var s in Sources(b))if(s.isPlaying)boss=s;
        float at25=1-(25-boss.minDistance)/(boss.maxDistance-boss.minDistance);
        Check("Boss spatial attenuation retains >=55% at 25m",at25>=.55f&&boss.spatialBlend==1);
        Check("Boss remains audible at 45m and fades out by 55m",boss.maxDistance>=50&&boss.maxDistance<=55);
        var c=New();c.Play(BeachAudioCue.BossTell,new UnityEngine.Vector3());c.Play(BeachAudioCue.Shot0);var normal=Sources(c)[4];
        Check("Ordinary authored attenuation and voice priority preserved",normal.minDistance==4&&normal.maxDistance==28&&normal.priority==80);
        c.Play(BeachAudioCue.UiClick);c.Play(BeachAudioCue.PlayerHurt);for(int i=0;i<12;i++)c.Play(BeachAudioCue.BossSlam,new UnityEngine.Vector3());
        Check("Boss burst preserves both reserved important voices",Has(c,BeachAudioCue.UiClick)&&Has(c,BeachAudioCue.PlayerHurt));
        var d=New();d.Play(BeachAudioCue.Star1);UnityEngine.AudioSource star=Sources(d)[0];
        Check("Star landing gain reaches .8 before shared effects slider",star.volume>=.8f*.8f&&star.spatialBlend==0);
        d.SetVolumes(.55f,0);Check("Shared effects mute also silences active star",star.volume==0);
        d.Play(BeachAudioCue.BossRoar);Check("Muted boss cannot start",!Has(d,BeachAudioCue.BossRoar));
        d.SetVolumes(.55f,.5f);Check("Shared effects slider updates active star",star.volume>=.4f&&star.volume<=.43f);
        var e=New();e.Play(BeachAudioCue.BossRoar);Call(e,"OnApplicationFocus",false);Check("Focus loss pauses boss",!Has(e,BeachAudioCue.BossRoar));
        e.Play(BeachAudioCue.BossSlam);Call(e,"OnApplicationPause",true);Call(e,"OnApplicationFocus",true);Check("Focus regain during app pause stays silent",!Has(e,BeachAudioCue.BossRoar)&&!Has(e,BeachAudioCue.BossSlam));
        Call(e,"OnApplicationPause",false);Check("Focus and app resume restore original boss",Has(e,BeachAudioCue.BossRoar)&&!Has(e,BeachAudioCue.BossSlam));
        e.StopBossCues();Check("Boss cancellation stops reserved boss voice",!Has(e,BeachAudioCue.BossRoar));
        var f=New();f.Play(BeachAudioCue.UiClick);f.Play(BeachAudioCue.BossFire);f.SetPhase(BeachRunPhase.Upgrade);
        Check("Phase transition stops boss and preserves UI",!Has(f,BeachAudioCue.BossFire)&&Has(f,BeachAudioCue.UiClick));
        var small=New(3);small.Play(BeachAudioCue.BossRoar);Check("Small authored pool still supports boss",Has(small,BeachAudioCue.BossRoar));
        small.Play(BeachAudioCue.Shot0);var reused=Sources(small)[2];
        Check("Shared legacy voice restores ordinary attenuation after boss",reused.minDistance==4&&reused.maxDistance==28&&reused.priority==80);
        var cooldown=New();var lookup=(BeachAudio.Sound[])typeof(BeachAudio).GetField("lookup",flags).GetValue(cooldown);
        lookup[(int)BeachAudioCue.BossTell].cooldown=.15f;cooldown.Play(BeachAudioCue.BossTell);cooldown.Play(BeachAudioCue.BossTell);
        int concurrent=0;foreach(var s in Sources(cooldown))if(s.isPlaying)concurrent++;
        Check("Boss duplicate-call cooldown remains enforced",concurrent==1);
        var levelCues=new[]{BeachAudioCue.BossTell,BeachAudioCue.BossClaw,BeachAudioCue.BossSlam,BeachAudioCue.BossGuard};
        var levelFloors=new[]{.50f,.62f,.62f,.95f};
        for(int i=0;i<levelCues.Length;i++)
        {
            var level=New();level.Play(levelCues[i]);UnityEngine.AudioSource played=null;
            foreach(var s in Sources(level))if(s.isPlaying)played=s;
            Check(levelCues[i]+" close-range cue gain meets its measured floor",played.volume>=levelFloors[i]*.8f);
            level.SetVolumes(.55f,.3f);bool scaled=System.Math.Abs(played.volume-levelFloors[i]*.3f)<.00001f;
            level.SetVolumes(.55f,0f);Check(levelCues[i]+" floor follows active effects slider and mute",scaled&&played.volume==0f);
        }
        Console.WriteLine("BeachAudio regression: "+passed+" passed, "+failed+" failed (stubbed engine; no playback/Unity import claim)");return failed;
    }
}
'@
$production = Get-Content -Raw 'Assets/Scripts/Audio/BeachAudio.cs'
$production = $production -replace '(?m)^using .+;\r?\n',''
Add-Type -CompilerOptions '/nowarn:0649,0414' -TypeDefinition ("using System;`nusing DG.Tweening;`nusing UnityEngine;`n" + $stubs + $production + $checks)
$failures = [BeachAudioRegression]::Run()
if ($failures -gt 0) { exit 1 }
