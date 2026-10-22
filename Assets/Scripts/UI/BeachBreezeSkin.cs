using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The battle palette also styles reward and confirmation button clones.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachBreezeSkin : MonoBehaviour
{
    [SerializeField]
    private Sprite panel;
    [SerializeField]
    private Sprite primary;
    [SerializeField]
    private Sprite option;
    [SerializeField]
    private Sprite circle;
    [SerializeField]
    private RectTransform raisedPauseCard;
    [SerializeField]
    private Sprite raisedPausePrimary;
    [SerializeField]
    private Sprite raisedPauseSecondary;
    public static readonly Color Text = new Color32(248, 244, 231, 255);
    public static readonly Color Ink = new Color32(21, 61, 73, 255);

    public void ApplyButton(UnityEngine.UI.Button button, bool emphasized = false)
    {
        if (button == null) return;
        if (button.GetComponent<BeachTouchControl>() != null || button.name == "Dash" || button.name == "Nova") return;
        bool raised = raisedPauseCard != null && button.transform.IsChildOf(raisedPauseCard);
        var image = button.GetComponent<UnityEngine.UI.Image>();
        if (image != null)
        {
            if (raised)
            {
                image.sprite = emphasized ? raisedPausePrimary : raisedPauseSecondary;
            }
            else
            {
                image.sprite = button.name == "Pause" ? circle : emphasized ? primary : button.name.StartsWith("Choice") || button.name.StartsWith("Supply") ? option : panel;
            }
            image.type = button.name == "Pause" ? UnityEngine.UI.Image.Type.Simple : UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = raised ? 2f : 1f;
            image.color = Color.white;
        }

        foreach (var depth in button.GetComponents<BeachPanelDepth>())
        {
            depth.enabled = false;
        }

        foreach (var shadow in button.GetComponents<UnityEngine.UI.Shadow>())
        {
            shadow.enabled = raised;
        }

        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.96f);
        colors.pressedColor = new Color(0.78f, 0.9f, 0.93f, 1f);
        colors.disabledColor = new Color(0.55f, 0.62f, 0.64f, 0.65f);
        button.colors = colors;
        foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.color = emphasized ? Ink : Text;
        }

        foreach (var graphic in button.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic is BeachVideoIcon || graphic is BeachBackArrowGraphic || graphic.name == "IdentityIcon")
            {
                graphic.color = emphasized ? Ink : Text;
            }
        }
    }

    public void ApplyRuntimeButtons()
    {
        foreach (var button in GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            ApplyButton(button, button.name == "Resume" || button.name == "StartGame");
        }
    }
}
