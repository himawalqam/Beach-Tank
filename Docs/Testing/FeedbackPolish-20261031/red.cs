var host = new GameObject("Star landing RED");
try {
    var stars = BeachStarRatingUI.Create(host.transform,"Stars");
    stars.Present(3,false);
    typeof(BeachStarRatingUI).GetMethod("Sample",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(stars,new object[]{0.2f,false});
    float y=((RectTransform)stars.transform.GetChild(0)).anchoredPosition.y;
    var run=new BeachRunModel();run.Begin(1);for(int w=0;w<3;w++){run.ClearWave();if(w<2)run.CompleteBuild();}run.SealChapterRating(100,100);
    string copy=BeachRunUI.ChapterResultText(run,new BeachProgress(),false);
    return "RED expected: falling Y="+y+" (>20 wanted); old verbose scoring="+copy.Contains("综合");
} finally {UnityEngine.Object.DestroyImmediate(host);}
