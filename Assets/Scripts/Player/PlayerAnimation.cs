using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimation : MonoBehaviour
{
    [Header("过渡设置")]
    [SerializeField] private float defaultTransitionDuration = 0.2f;
    [SerializeField] private float quickTransitionDuration = 0.1f;
    [SerializeField] private float layerFadeSpeed = 5f; // 新增：图层权重的淡入淡出速度 (5f 代表大约 0.2 秒淡出)

    [Header("诊断")]
    [SerializeField] private bool logAnimationTransitions = true;

    private Animator animator;
    private string[] currentAnimations = new string[2] { "", "" };
    private int lastBaseStateHash;

    // 记录每层目标权重的数组（Layer 0 永远是 1，Layer 1 默认是 0）
    private float[] targetLayerWeights = new float[2] { 1f, 0f };

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        // 核心魔法：每帧平滑过渡 Layer 1 的权重
        float currentWeight = animator.GetLayerWeight(1);
        if (!Mathf.Approximately(currentWeight, targetLayerWeights[1]))
        {
            animator.SetLayerWeight(1, Mathf.MoveTowards(currentWeight, targetLayerWeights[1], layerFadeSpeed * Time.deltaTime));
        }
    }

    private void LateUpdate()
    {
        if (!logAnimationTransitions) return;

        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        if (stateInfo.fullPathHash == lastBaseStateHash) return;

        lastBaseStateHash = stateInfo.fullPathHash;
        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
        string clipName = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "None";
        Debug.Log($"[AnimDiag] event=ANIMATOR_STATE frame={Time.frameCount} requested={currentAnimations[0]} clip={clipName} stateHash={stateInfo.fullPathHash} inTransition={animator.IsInTransition(0)}", this);
    }

    public void Play(string animationName, int layer = 0, float transitionDuration = -1f, float normalizedTime = 0f)
    {
        // 如果要在上半身播放动画，立刻将目标权重设为 1
        if (layer > 0) targetLayerWeights[layer] = 1f;

        int targetStateHash = Animator.StringToHash(animationName);
        bool currentStateMatches = animator.GetCurrentAnimatorStateInfo(layer).shortNameHash == targetStateHash;
        bool nextStateMatches = animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).shortNameHash == targetStateHash;
        if (currentAnimations[layer] == animationName && (currentStateMatches || nextStateMatches)) return;
        currentAnimations[layer] = animationName;

        float duration = transitionDuration >= 0f ? transitionDuration : defaultTransitionDuration;
        if (logAnimationTransitions) Debug.Log($"[AnimDiag] event=PLAY frame={Time.frameCount} animation={animationName} layer={layer} duration={duration:F3}", this);
        animator.CrossFadeInFixedTime(animationName, duration, layer, normalizedTime);
    }

    public void PlayForce(string animationName, int layer = 0, float transitionDuration = -1f, float normalizedTime = 0f)
    {
        if (layer > 0) targetLayerWeights[layer] = 1f;

        currentAnimations[layer] = animationName;
        float duration = transitionDuration >= 0f ? transitionDuration : quickTransitionDuration;
        if (logAnimationTransitions) Debug.Log($"[AnimDiag] event=PLAY_FORCE frame={Time.frameCount} animation={animationName} layer={layer} duration={duration:F3}", this);
        animator.CrossFadeInFixedTime(animationName, duration, layer, normalizedTime);
    }

    // 【全新方法】：停止某一层（通过平滑降权重的方式，将控制权还给 Base Layer）
    public void StopLayer(int layer)
    {
        if (layer > 0)
        {
            targetLayerWeights[layer] = 0f; // 目标权重归零，Update 里会平滑淡出
            currentAnimations[layer] = "";  // 清除状态记录，允许下次重新触发
        }
    }

    public bool IsAnimationFinished(int layer = 0)
    {
        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(layer);
        return stateInfo.normalizedTime >= 1f && !animator.IsInTransition(layer);
    }
}
