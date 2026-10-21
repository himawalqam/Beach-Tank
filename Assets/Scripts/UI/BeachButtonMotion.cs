using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class BeachButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Tween motion;
    private UnityEngine.UI.Selectable selectable;
    private Vector3 baseScale;
    private bool cached;
    private bool pressed;

    private void Awake()
    {
        selectable = GetComponent<UnityEngine.UI.Selectable>();
        CacheScale();
    }

    private void CacheScale()
    {
        if (!cached)
        {
            baseScale = transform.localScale;
            cached = true;
        }
    }

    private void OnEnable()
    {
        CacheScale();
        transform.localScale = baseScale;
    }

    public void SetBaseScale(Vector3 authoredScale)
    {
        motion?.Kill();
        motion = null;
        baseScale = authoredScale;
        cached = true;
        transform.localScale = baseScale;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        pressed = true;
        Animate(0.94f, 0.08f);
    }

    public void OnPointerUp(PointerEventData e)
    {
        pressed = false;
        Animate(1f, 0.18f);
    }

    public void OnPointerExit(PointerEventData e)
    {
        pressed = false;
        Animate(1f, 0.18f);
    }

    private void Animate(float scale, float seconds)
    {
        CacheScale();
        Vector3 current = transform.localScale;
        motion?.Kill();
        transform.localScale = current;
        Tween next = transform.DOScale(baseScale * scale, seconds).SetEase(Ease.OutQuad).SetUpdate(true).SetAutoKill(false).SetLink(gameObject);
        motion = next;
        next.OnComplete(() =>
        {
            if (motion == next && !pressed)
            {
                transform.localScale = baseScale;
            }
        }).OnKill(() =>
        {
            if (motion == next)
            {
                motion = null;
                pressed = false;
                transform.localScale = baseScale;
            }
        });
    }

    private void OnDisable()
    {
        pressed = false;
        motion?.Kill();
        motion = null;
        if (cached)
        {
            transform.localScale = baseScale;
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            OnDisable();
        }
    }
}
