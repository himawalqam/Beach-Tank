using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// The departing scene owns its loading screen; no persistent second Canvas.
/// </summary>
public sealed class BeachSceneLoader : MonoBehaviour
{
    [SerializeField]
    private GameObject panel;
    [SerializeField]
    private BeachAudio soundscape;
    [SerializeField]
    private GameObject arrivalShade;
    [SerializeField]
    private Animator crewAnimator;
    [SerializeField]
    private TextMeshProUGUI title;
    [SerializeField]
    private TextMeshProUGUI progressLabel;
    [SerializeField]
    private TextMeshProUGUI tip;
    private AsyncOperation operation;
    private bool loading;
    private static readonly string[] LoadingLabels = { "正在加载", "正在加载·", "正在加载··", "正在加载···" };

    public bool IsLoading => loading;

    private void Awake()
    {
        if (arrivalShade != null)
        {
            var transition = arrivalShade.GetComponent<BeachUITransition>();
            if (transition == null)
            {
                transition = arrivalShade.AddComponent<BeachUITransition>();
            }

            transition.ConfigureInput(false);
            foreach (var graphic in arrivalShade.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                graphic.raycastTarget = false;
            }
        }

        BeachUITransition.Set(panel, false, true);
        BeachUITransition.Set(arrivalShade, true, true);
    }

    private void Start() => BeachUITransition.Set(arrivalShade, false);

    public bool Launch(int chapter, bool resume = false, bool tacticalPrototype = false)
    {
        if (loading || chapter < 1 || chapter > BeachChapterCatalog.ChapterCount) return false;
        operation = BeachSceneFlow.Launch(chapter, true, resume, tacticalPrototype);
        if (operation == null) return false;
        StartCoroutine(Load(chapter, false, tacticalPrototype));
        return true;
    }

    public void ReturnToHub()
    {
        if (loading) return;
        operation = BeachSceneFlow.ReturnToHub(true);
        if (operation != null)
        {
            StartCoroutine(Load(0, true));
        }
    }

    private IEnumerator Load(int chapter, bool returning, bool tacticalPrototype = false)
    {
        loading = true;
        Time.timeScale = 1f;
        if (soundscape != null)
        {
            soundscape.FadeForSceneChange();
        }

        title.text = returning ? "返回海岸营地" : "第 " + chapter + " 章 · " + BeachChapterCatalog.Get(chapter).Title;
        tip.text = returning ? "金币与收藏已保存 · 回营地更换装备" : "左手移动 · 右侧拖动转向\n按住开火可同时转向 · 冲刺越过险境";
        if (!returning)
        {
            tip.text = BeachChapterCatalog.Get(chapter).Story;
            var storyFont = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
            if (storyFont != null) tip.font = storyFont;
        }

        if (tacticalPrototype)
        {
            title.text = "战术试玩 · 港口夺药";
            tip.text = "可直接夺药 · 射毁指挥站限制精英\n操作起重机形成掩体 · 两项均可跳过";
        }

        progressLabel.text = "正在加载…";
        double started = Time.realtimeSinceStartupAsDouble;
        BeachUITransition.Set(panel, true);
        if (crewAnimator != null)
        {
            crewAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            crewAnimator.Rebind();
            crewAnimator.Play(0, 0, 0f);
        }

        yield return new WaitForSecondsRealtime(0.22f);
        while (operation.progress < 0.9f || Time.realtimeSinceStartupAsDouble - started < 0.65)
        {
            int dots = (int)((Time.realtimeSinceStartupAsDouble - started) * 2.5) % LoadingLabels.Length;
            if (progressLabel.text != LoadingLabels[dots])
            {
                progressLabel.text = LoadingLabels[dots];
            }

            yield return new WaitForSecondsRealtime(0.10f);
        }

        progressLabel.text = returning ? "补给小队到家啦" : "补给就绪，出发！";
        yield return new WaitForSecondsRealtime(0.18f);
        operation.allowSceneActivation = true;
    }

    private void OnDestroy()
    {
        if (operation != null && !operation.isDone)
        {
            operation.allowSceneActivation = true;
        }
    }
}
