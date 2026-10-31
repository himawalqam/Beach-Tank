if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
var report = new System.Collections.Generic.List<string>();
int checks = 0;
Action<bool,string> check = (ok,message) => { checks++; if (!ok) throw new InvalidOperationException(message); };
Func<object,string,object> field = (o,n) => o.GetType().GetField(n,flags).GetValue(o);
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    foreach (bool hub in new[] { false, true })
    using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { hub }))
    {
        var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
        var safe = root.transform.Find("SafeArea");
        foreach (var size in new[] { new Vector2Int(960,540), new Vector2Int(1600,900), new Vector2Int(2400,1080), new Vector2Int(1440,1080) })
        {
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x,size.y,new Rect(24,12,size.x-48,size.y-24) });
            string state;
            if (!hub)
            {
                var view = root.GetComponent<BeachRunUI>();
                typeof(BeachRunUI).GetField("controller",flags).SetValue(view,null);
                var run = new BeachRunModel();
                run.Begin(1);
                run.TickAction(210f);
                for(int k=0;k<BeachChapterRating.KillTarget(1);k++) run.RecordKill();
                for(int w=0;w<3;w++){run.ClearWave();if(w<2)run.CompleteBuild();}
                run.SealChapterRating(100f,100f);
                var resultProgress = new BeachProgress();
                new BeachRewardService(resultProgress,p => true).SettleVictory(run,1);
                view.Show(run,resultProgress,new BeachBuild[3]);
                fixtureType.GetMethod("Layout").Invoke(fixture,null);
                var detail = (TMPro.TextMeshProUGUI)field(view,"resultDetail");
                var title = (TMPro.TextMeshProUGUI)field(view,"resultTitle");
                var stars = root.GetComponentInChildren<BeachStarRatingUI>();
                check(stars != null && stars.GetComponentsInChildren<BeachStarGraphic>().Length==3,"Result has three vector seals");
                check(detail.transform.parent.GetComponent<UnityEngine.UI.Image>().color==BeachShopPresentation.Paper,"Result matches shop paper palette");
                check(!detail.text.Contains("综合") && !detail.text.Contains("击杀"),"Result stays concise");
                var pixels = fixtureType.GetMethod("Pixels");
                var starBounds = (Rect)pixels.Invoke(fixture,new object[]{(RectTransform)stars.transform});
                foreach(var label in new[]{detail,title})
                {
                    label.ForceMeshUpdate();
                    check(!label.isTextOverflowing,size+" result text overflows "+label.name);
                    check(!starBounds.Overlaps((Rect)pixels.Invoke(fixture,new object[]{label.rectTransform})),"Stars overlap result text");
                }
                foreach(var button in new[]{"restartButton","resultMenuButton","resultUpgradeButton"})
                {
                    var item=(UnityEngine.UI.Button)field(view,button);
                    check(!starBounds.Overlaps((Rect)pixels.Invoke(fixture,new object[]{(RectTransform)item.transform})),"Stars cover "+button);
                }
                view.Show(run,resultProgress,new BeachBuild[3]);
                check(root.GetComponentsInChildren<BeachStarRatingUI>(true).Length==1,"Save retry duplicates star strip");
                state="Result";
            }
            else
            {
                var menu = root.GetComponentInChildren<BeachChapterMenu>(true);
                var progress = new BeachProgress();
                typeof(BeachProgress).GetMethod("ClaimChapterGold",flags).Invoke(progress,new object[]{1,3});
                menu.Open(25,1,id=>{},progress);
                fixtureType.GetMethod("Layout").Invoke(fixture,null);
                menu.Layout();
                var strips=menu.GetComponentsInChildren<BeachStarRatingUI>(true);
                check(strips.Length==25,"Every chapter has a history strip");
                check(strips[0].GetComponentsInChildren<BeachStarGraphic>().All(s=>(bool)typeof(BeachStarGraphic).GetField("filled",flags).GetValue(s)),"History reflects actual ledger");
                check(strips[1].GetComponentsInChildren<BeachStarGraphic>().All(s=>!(bool)typeof(BeachStarGraphic).GetField("filled",flags).GetValue(s)),"Unplayed chapters show empty stars");
                check(menu.GetComponentsInChildren<BeachStarGraphic>(true).All(s=>!s.raycastTarget),"History intercepts chart gestures");
                var detail=(TMPro.TextMeshProUGUI)field(menu,"detailLabel");
                detail.ForceMeshUpdate();
                check(!detail.isTextOverflowing,size+" chapter detail overflows");
                state="Chapters";
            }
            var camera=(Camera)fixtureType.GetField("Camera").GetValue(fixture);
            var texture=(RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture,null);
            var previous=RenderTexture.active;
            var bitmap=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);
            try
            {
                camera.Render();RenderTexture.active=texture;
                bitmap.ReadPixels(new Rect(0,0,size.x,size.y),0,0);bitmap.Apply();
                System.IO.File.WriteAllBytes("Docs/Testing/FeedbackPolish-20261031/"+state+"-"+size.x+"x"+size.y+".png",bitmap.EncodeToPNG());
            }
            finally {RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(bitmap);}
            report.Add(state+" "+size+" passed");
        }
    }
}
finally
{
    if(opened)UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle,true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
report.Add("UI: "+checks+" checks passed; 8 renders, real cloned canvases, no Play Mode.");
System.IO.File.WriteAllLines("Docs/Testing/FeedbackPolish-20261031/ui.txt",report);
return string.Join("\n",report.ToArray());
