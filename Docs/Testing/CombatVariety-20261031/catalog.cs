int checks=0;Action<bool,string> check=(ok,message)=>{checks++;if(!ok)throw new Exception(message);};
var counts=new System.Collections.Generic.Dictionary<BeachCombatObjectiveKind,int>();
int escorts=0,guards=0;
for(int c=1;c<=25;c++)for(int w=1;w<=3;w++)
{
 var stage=BeachStageCatalog.Get(c,w);
 check(stage.Region>=1&&stage.Region<=3,"Every stage keeps a real map region");
 if(c<=5)check(stage.CombatObjective==BeachCombatObjectiveKind.None,"Tutorial fivechapters preserved");
 if(c>=6&&c<=24)
 {
  check(stage.Task==BeachTaskKind.None,"No later relay/repair/return collision errands");
  check(stage.Mission!=BeachMissionType.Recover&&stage.Mission!=BeachMissionType.Deliver&&stage.Mission!=BeachMissionType.Sprint,"No later pickup/carry/run-through main objectives");
 }
 if(stage.CombatObjective!=BeachCombatObjectiveKind.None)
 {
  if(!counts.ContainsKey(stage.CombatObjective))counts[stage.CombatObjective]=0;
  counts[stage.CombatObjective]++;
  check(stage.Operation==BeachOperationKind.None&&stage.Task==BeachTaskKind.None,"Exactly one objective owner");
  check(BeachChapterRating.TimeTarget(c)>=stage.Seconds,"New objective timer has scoring allowance");
 }
 if(stage.Mission==BeachMissionType.Escort)escorts++;
 if(stage.Mission==BeachMissionType.Defend&&stage.CombatObjective==BeachCombatObjectiveKind.None)guards++;
 check(BeachStoryCatalog.StageLine(c,w).Length<=36,"Communications stay short");
}
check(counts[BeachCombatObjectiveKind.DualRelayDefense]==9,"Nine dualrelay battles");
check(counts[BeachCombatObjectiveKind.ConvoyIntercept]==5,"Five moving interceptions");
check(counts[BeachCombatObjectiveKind.BatterySiege]==7,"Seven artillerywindow battles");
check(escorts==8&&guards==8,"Eight escort and eight ordinary guard stages");
check(BeachStageCatalog.Get(6,2).Operation==BeachOperationKind.Intercept&&BeachStageCatalog.Get(6,3).Operation==BeachOperationKind.RescueSignal,"Existing active interception/rescue missions preserved");
foreach(int c in new[]{4,10,12,15,18,20,23,24})check(BeachStageCatalog.Get(c,3).Mission==BeachMissionType.Eliminate&&BeachChapterCatalog.Get(c).BossTier>0,"Original bosswave preserved");
check(BeachStageCatalog.Get(25,3).Operation==BeachOperationKind.DragonEscape,"Final dragon flow preserved");
for(int c=1;c<=25;c++)check(BeachChapterRating.Gold(c,1)==26&&BeachChapterRating.Gold(c,2)==39&&BeachChapterRating.Gold(c,3)==60,"Chapter award schedule unchanged");
return "Campaign integration: "+checks+" checks passed; 21 new combat, 8 escorts, 8 guards.";
