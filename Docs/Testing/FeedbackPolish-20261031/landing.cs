var flags = System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var host = new GameObject("Landing sample");
var priorTime=Time.timeScale;
int checks=0;
Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception(name);checks++;};
try
{
    var view=BeachStarRatingUI.Create(host.transform,"Stars");
    var sample=typeof(BeachStarRatingUI).GetMethod("Sample",flags);
    var sounded=typeof(BeachStarRatingUI).GetField("sounded",flags);
    for(int count=1;count<=3;count++)
    {
        view.Present(count,false);
        Time.timeScale=0f;
        sample.Invoke(view,new object[]{0.2f,true});
        var first=(RectTransform)view.transform.GetChild(0);
        check(first.anchoredPosition.y>20f && first.localScale.y>1f,"Star accelerates from above");
        check((int)sounded.GetValue(view)==0,"No chime before first contact");
        sample.Invoke(view,new object[]{0.34f,true});
        check(first.anchoredPosition.y<0.001f && first.localScale.x>first.localScale.y,"Contact compresses star");
        check((int)sounded.GetValue(view)==1,"First cue occurs exactly on contact");
        foreach(float t in new[]{0.5f,0.74f,0.9f,1.15f,1.6f})sample.Invoke(view,new object[]{t,true});
        check((int)sounded.GetValue(view)==count,"Only awarded stars play cues");
        sample.Invoke(view,new object[]{2f,true});
        check((int)sounded.GetValue(view)==count,"No repeated landing audio");
        for(int i=0;i<3;i++)
        {
            var item=(RectTransform)view.transform.GetChild(i);
            check(item.anchoredPosition==Vector2.zero && item.localScale==Vector3.one,"All stamps settle at rest");
            check(!item.GetComponent<BeachStarGraphic>().raycastTarget,"Slam never captures input");
        }
        var run=new BeachRunModel();run.Begin(1);
        for(int w=0;w<3;w++){run.ClearWave();if(w<2)run.CompleteBuild();}
        typeof(BeachRunModel).GetProperty("ResultStars").GetSetMethod(true).Invoke(run,new object[]{count});
        string copy=BeachRunUI.ChapterResultText(run,new BeachProgress(),false);
        check(copy.Split('\n').Length==2 && !copy.Contains("综合") && !copy.Contains("击杀") && !copy.Contains("复活"),"Only verdict and payout remain");
        check(BeachRunUI.ChapterResultText(run,null,true).Contains("待保存"),"Uncommitted rewards stay explicit");
        check(BeachRunUI.ChapterResultText(run,null,true,true).Contains("已入账"),"Saved coins and pending records remain distinct");
    }
    float[] original={1.05f,.55f,2.5f,1.9f,1.25f,1.3f};
    for(int i=0;i<6;i++)check(Mathf.Abs(BeachRecoil.ForWeapon(i).Camera.x-original[i]*.65f)<.0001f,"Six camera kicks reduced35percent");
}
finally{Time.timeScale=priorTime;UnityEngine.Object.DestroyImmediate(host);}
return "Landing/copy/camera: "+checks+" checks passed";
