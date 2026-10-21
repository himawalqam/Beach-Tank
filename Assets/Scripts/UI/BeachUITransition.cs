using DG.Tweening;
using UnityEngine;

/// <summary>
/// One interruptible, unscaled transition for each authored screen.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachUITransition : MonoBehaviour
{
    [SerializeField]
    private RectTransform content;
    [SerializeField]
    private bool fadeOnly;
    [SerializeField]
    private bool interactiveDuringShow;
    [SerializeField]
    private bool blocksInput = true;
    private CanvasGroup group;
    private Sequence motion;
    private bool initialized;
    private bool visible;
    private Vector2 restingPosition;

    public bool Visible => initialized ? visible : gameObject.activeSelf;

    public void ConfigureInput(bool block, bool immediateInteraction = false)
    {
        blocksInput = block;
        interactiveDuringShow = immediateInteraction;
        Cache();
        group.blocksRaycasts = block && Visible;
        group.interactable = block && Visible;
    }

    private void Cache()
    {
        if (initialized) return;
        initialized = true;
        visible = gameObject.activeSelf;
        group = GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = gameObject.AddComponent<CanvasGroup>();
        }

        if (content == null)
        {
            content = transform.Find("Card") as RectTransform ?? transform.Find("Body") as RectTransform;
        }

        if (content != null)
        {
            restingPosition = content.anchoredPosition;
        }
    }

    public static void Set(GameObject screen, bool show, bool immediate = false)
    {
        if (screen == null) return;
        var transition = screen.GetComponent<BeachUITransition>();
        if (transition == null)
        {
            transition = screen.AddComponent<BeachUITransition>();
        }

        transition.Present(show, immediate || !Application.isPlaying);
    }

    public void Present(bool show, bool immediate = false)
    {
        Cache();
        if (!immediate && visible == show && gameObject.activeSelf == show) return;
        if (!immediate && visible == show && motion != null && motion.IsActive()) return;
        motion?.Kill();
        motion = null;
        visible = show;
        if (immediate)
        {
            group.alpha = 1f;
            group.interactable = show && blocksInput;
            group.blocksRaycasts = show && blocksInput;
            if (content != null)
            {
                content.localScale = Vector3.one;
                content.anchoredPosition = restingPosition;
            }

            gameObject.SetActive(show);
            return;
        }

        group.interactable = show && interactiveDuringShow && blocksInput;
        // Keep the closing modal's shade blocking taps until its fade finishes.
        group.blocksRaycasts = blocksInput;
        if (show && !gameObject.activeSelf)
        {
            group.alpha = 0f;
            if (content != null && !fadeOnly)
            {
                content.anchoredPosition = restingPosition + Vector2.down * 10f;
            }

            gameObject.SetActive(true);
        }

        motion = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDestroy);
        motion.Join(group.DOFade(show ? 1f : 0f, show ? 0.22f : 0.16f));
        if (content != null && !fadeOnly)
        {
            motion.Join(content.DOAnchorPos(show ? restingPosition : restingPosition + Vector2.down * 8f, show ? 0.22f : 0.16f).SetEase(Ease.OutQuad));
        }

        motion.OnComplete(() =>
        {
            motion = null;
            group.interactable = show && blocksInput;
            group.blocksRaycasts = show && blocksInput;
            if (!show)
            {
                gameObject.SetActive(false);
            }
        });
    }

    private void OnDisable()
    {
        motion?.Kill();
        motion = null;
        visible = false;
        if (content != null)
        {
            content.anchoredPosition = restingPosition;
            content.localScale = Vector3.one;
        }

        if (group != null)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        motion?.Kill();
    }
}
