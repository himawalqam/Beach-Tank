using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small variants on authored controls. Decoration never consumes touches.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachUIVariant : MonoBehaviour
{
    public enum Kind
    {
        Build,
        Weapon,
        Character,
        Reward,
        Danger,
        Secondary
    }

    [SerializeField]
    private Kind kind;
    [SerializeField]
    private Image accent;
    [SerializeField]
    private Image icon;
    [SerializeField]
    private Sprite waterIcon;
    [SerializeField]
    private Sprite powderIcon;
    [SerializeField]
    private Sprite reloadIcon;
    [SerializeField]
    private Sprite fireIcon;
    [SerializeField]
    private Sprite rewardBackground;

    public Sprite RewardBackground => rewardBackground;

    private static readonly Color Ink = new Color32(34, 76, 96, 255);
    private static readonly Color Sea = new Color32(42, 145, 180, 255);
    private static readonly Color Gold = new Color32(207, 156, 55, 255);

    public void SetState(bool locked, bool selected)
    {
        if (accent != null)
        {
            accent.color = selected ? Gold : locked ? new Color(0.5f, 0.55f, 0.55f, 0.65f) : Sea;
        }

        if (icon != null)
        {
            icon.color = locked ? new Color(0.6f, 0.65f, 0.67f) : Ink;
        }

        var background = GetComponent<Image>();
        if (background != null && (kind == Kind.Weapon || kind == Kind.Character))
        {
            background.color = selected ? new Color(0.85f, 0.95f, 1f) : locked ? new Color(0.82f, 0.84f, 0.84f) : Color.white;
        }
    }

    public void SetBuild(BeachBuild build)
    {
        bool water = build == BeachBuild.TideRounds || build == BeachBuild.ElectricEel || build == BeachBuild.TidalShield;
        bool powder = build == BeachBuild.PowderRounds || build == BeachBuild.ChainPowder;
        if (accent != null)
        {
            accent.color = water ? Sea : powder ? Gold : Ink;
        }

        if (icon != null)
        {
            icon.sprite = water ? waterIcon : powder ? powderIcon : build == BeachBuild.TacticalReload ? reloadIcon : fireIcon;
            icon.color = GetComponentInParent<BeachBreezeSkin>() != null ? BeachBreezeSkin.Text : Ink;
        }
    }

    public static void State(Button button, bool locked, bool selected)
    {
        if (button != null)
        {
            var variant = button.GetComponent<BeachUIVariant>();
            if (variant != null)
            {
                variant.SetState(locked, selected);
            }
        }
    }

    public static void Build(Button button, BeachBuild build)
    {
        if (button != null)
        {
            var variant = button.GetComponent<BeachUIVariant>();
            if (variant != null)
            {
                variant.SetBuild(build);
            }
        }
    }
}
