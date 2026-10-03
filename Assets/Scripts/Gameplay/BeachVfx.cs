using System.Collections.Generic;
using UnityEngine;

/// <summary>Separate authored effects with a shared hard budget; visuals never decide gameplay damage.</summary>
public sealed class BeachVfx : MonoBehaviour
{
    public enum Cue { Impact, Blast, Water, Collect, Muzzle }
    private static readonly List<BeachVfx> pool=new List<BeachVfx>(36);
    private static readonly GameObject[] prefabs=new GameObject[5];
    private ParticleSystem[] systems;
    private Cue kind;
    private float availableAt;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool(){pool.Clear();for(int i=0;i<prefabs.Length;i++)prefabs[i]=null;}
    public static void Play(Cue cue,Vector3 point,Vector3 normal=default)
    {
        if(!Application.isPlaying)return;
        int index=(int)cue;
        if(prefabs[index]==null)prefabs[index]=Resources.Load<GameObject>("BeachAnime/"+cue);
        if(prefabs[index]==null)return;
        BeachVfx effect=null;
        for(int i=pool.Count-1;i>=0;i--)
        {
            if(pool[i]==null){pool.RemoveAt(i);continue;}
            if(pool[i].kind==cue && pool[i].availableAt<=Time.time)effect=pool[i];
        }
        int capacity=cue==Cue.Impact?12:cue==Cue.Muzzle?6:cue==Cue.Blast?12:3;
        int kindCount=0;foreach(var item in pool)if(item!=null && item.kind==cue)kindCount++;
        if(effect==null && kindCount<capacity && pool.Count<36)
        {
            effect=Instantiate(prefabs[index]).AddComponent<BeachVfx>();effect.kind=cue;
            effect.systems=effect.GetComponentsInChildren<ParticleSystem>();pool.Add(effect);
        }
        if(effect==null)return;
        effect.transform.SetPositionAndRotation(point,Quaternion.LookRotation(normal.sqrMagnitude>.01f?normal:Vector3.up));
        effect.availableAt=Time.time+(cue==Cue.Blast?2.8f:cue==Cue.Water?1.4f:cue==Cue.Collect?1.2f:.55f);
        foreach(var ps in effect.systems){ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);ps.Play(false);}
    }
}
