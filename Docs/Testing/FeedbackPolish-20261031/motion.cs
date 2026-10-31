var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var type=typeof(BeachValidationUI).GetNestedType("Fixture",System.Reflection.BindingFlags.NonPublic);
var original=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened=!battle.isLoaded;
if(opened)battle=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene,UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using(var fixture=(IDisposable)Activator.CreateInstance(type,new object[]{false}))
    {
        type.GetMethod("Resize").Invoke(fixture,new object[]{1600,900,new Rect(24,12,1552,876)});
        var root=(GameObject)type.GetField("Root").GetValue(fixture);
        var view=root.GetComponent<BeachRunUI>();
        typeof(BeachRunUI).GetField("controller",flags).SetValue(view,null);
        var run=new BeachRunModel();run.Begin(1);
        for(int k=0;k<13;k++)run.RecordKill();run.TickAction(90f);
        for(int i=0;i<3;i++){run.ClearWave();if(i<2)run.CompleteBuild();}run.SealChapterRating(100f,100f);
        var progress=new BeachProgress();new BeachRewardService(progress,p=>true).SettleVictory(run,1);
        view.Show(run,progress,new BeachBuild[3]);
        type.GetMethod("Layout").Invoke(fixture,null);
        var stars=root.GetComponentInChildren<BeachStarRatingUI>();
        foreach(float t in new[]{.2f,.34f,.54f,1.6f})
        {
            typeof(BeachStarRatingUI).GetMethod("Sample",flags).Invoke(stars,new object[]{t,false});
            Canvas.ForceUpdateCanvases();
            var camera=(Camera)type.GetField("Camera").GetValue(fixture);
            var texture=(RenderTexture)type.GetProperty("Texture").GetValue(fixture,null);
            var prior=RenderTexture.active;
            var bitmap=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try{camera.Render();RenderTexture.active=texture;bitmap.ReadPixels(new Rect(0,0,1600,900),0,0);bitmap.Apply();System.IO.File.WriteAllBytes("Docs/Testing/FeedbackPolish-20261031/Landing-"+Mathf.RoundToInt(t*1000)+"ms.png",bitmap.EncodeToPNG());}
            finally{RenderTexture.active=prior;UnityEngine.Object.DestroyImmediate(bitmap);}
        }
    }
}
finally{if(opened)UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);}
return "Captured four landing phases with real canvas clipping and shop palette.";
