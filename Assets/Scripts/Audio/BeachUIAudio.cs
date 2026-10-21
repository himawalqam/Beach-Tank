using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attaches one reusable click listener, including inactive menus opened later.
/// </summary>
public sealed class BeachUIAudio : MonoBehaviour
{
    [SerializeField]
    private BeachAudio soundscape;
    private Button button;
    private Toggle toggle;

    private void Awake()
    {
        button = GetComponent<Button>();
        toggle = GetComponent<Toggle>();
    }

    private void OnEnable()
    {
        if (button != null)
        {
            button.onClick.AddListener(Click);
        }

        if (toggle != null)
        {
            toggle.onValueChanged.AddListener(ToggleChanged);
        }
    }

    private void OnDisable()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(Click);
        }

        if (toggle != null)
        {
            toggle.onValueChanged.RemoveListener(ToggleChanged);
        }
    }

    private void Click()
    {
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.UiClick);
        }
    }

    private void ToggleChanged(bool value) => Click();
}
