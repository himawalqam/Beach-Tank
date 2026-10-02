using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class BeachButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Tween motion;
    private UnityEngine.UI.Selectable selectable;
    private void Awake() => selectable = GetComponent<UnityEngine.UI.Selectable>();
    public void OnPointerDown(PointerEventData e)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        Animate(0.94f, 0.08f);
    }
    public void OnPointerUp(PointerEventData e) => Animate(1f, 0.18f);
    public void OnPointerExit(PointerEventData e) => Animate(1f, 0.18f);
    private void Animate(float scale, float seconds)
    {
        motion?.Kill();
        motion = transform.DOScale(scale, seconds).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }
    private void OnDisable() { motion?.Kill(); transform.localScale = Vector3.one; }
}
