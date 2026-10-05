using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class BeachThreatValidation
{
    public static string Run()
    {
        int checks=0;Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidOperationException(name);checks++;};
        foreach(int chapter in new[]{1,4,5,7,11,16,25})for(int wave=1;wave<=3;wave++)
        {
            var plan=BeachThreatPlan.Create(chapter,wave);check(plan.Length<=8 && plan.Sum(k=>BeachThreatPlan.Cost(k))<=BeachThreatPlan.Budget(chapter,wave),"Bounded threat plan");
            check(plan.All(k=>BeachThreatPlan.Unlock(k)<=chapter),"Mechanism introduced in correct act");
        }
        check(BeachThreatPlan.Create(25,3).Distinct().Count()>=5,"Final act combines learned threats");
        check(BeachEnemyArchetype.ShieldFactor(Vector3.forward,Vector3.forward)==.2f && BeachEnemyArchetype.ShieldFactor(Vector3.forward,Vector3.back)==1f && BeachEnemyArchetype.ShieldFactor(Vector3.forward,Vector3.right)==1f,"Shield rewards flank and rear");
        check(BeachEnemyArchetype.SegmentDistance(new Vector3(1,0,2),Vector3.zero,new Vector3(0,0,4))==1,"Charge sweep detects crossed path");
        foreach(BeachEnemyKind kind in Enum.GetValues(typeof(BeachEnemyKind)))
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/"+kind+".prefab");
            check(prefab!=null && prefab.GetComponent<BeachEnemyArchetype>().Kind==kind && prefab.GetComponent<EnemyAI>()!=null && prefab.GetComponentInChildren<SkinnedMeshRenderer>()!=null,"Playable authored rig "+kind);
        }
        return checks+" threat/rig checks passed; runtime attack smoke checks follow in PlayMode.";
    }
}
