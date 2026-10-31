var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var host = new GameObject("Isolated star timeline");
int checks = 0;
try
{
    var view = BeachStarRatingUI.Create(host.transform, "Stars");
    var sample = typeof(BeachStarRatingUI).GetMethod("Sample", flags);
    var count = typeof(BeachStarGraphic).GetField("filled", flags);
    for (int earned = 0; earned <= 3; earned++)
    {
        view.Present(earned, false);
        foreach (float time in new[] { 0f, 0.2f, 0.52f, 0.84f, 1.5f, 20f })
        {
            sample.Invoke(view, new object[] { time, false });
            var stars = view.GetComponentsInChildren<BeachStarGraphic>();
            for (int i = 0; i < 3; i++)
            {
                bool expected = i < earned && time >= 0.18f + i * 0.32f;
                if ((bool)count.GetValue(stars[i]) != expected) throw new Exception("Star reveal ordering");
                if (stars[i].raycastTarget || stars[i].transform.localScale.x > 1.181f) throw new Exception("Decorative stars block input or exceed bounded animation");
                checks += 2;
            }
        }
    }
    Time.timeScale = 0f;
    sample.Invoke(view, new object[] { 1.5f, false });
    if (view.transform.childCount != 3) throw new Exception("Repeated presentation grows hierarchy");
    checks++;
    for (int i = 1; i <= 3; i++)
    {
        var clip = Resources.Load<AudioClip>("BeachRatings/Star" + i);
        if (clip == null || clip.samples < 1000 || clip.channels != 1) throw new Exception("Missing playable star chime");
        checks++;
    }
}
finally
{
    Time.timeScale = 1f;
    UnityEngine.Object.DestroyImmediate(host);
}
return "Stars: " + checks + " reveal/input/pool/audio checks passed.";
