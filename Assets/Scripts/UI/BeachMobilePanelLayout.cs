using UnityEngine;

/// <summary>
/// Taller cards cap their width on long phones and stay inside the safe area.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class BeachMobilePanelLayout : MonoBehaviour
{
    private RectTransform safe;
    private Vector2 lastSize;

    private void OnEnable()
    {
        safe = transform.Find("SafeArea") as RectTransform;
        lastSize = Vector2.zero;
    }

    private void LateUpdate()
    {
        if (safe == null || safe.rect.width <= 0 || lastSize == safe.rect.size) return;
        lastSize = safe.rect.size;
        foreach (Transform panel in safe)
        {
            if (panel.name == "ShopPanel") continue;
            var card = panel.Find("Card") as RectTransform ?? panel.Find("Body") as RectTransform;
            if (card == null) continue;
            float width = 1080;
            float height = 730;
            if (panel.name == "PausePanel")
            {
                width = 900;
                height = 760;
            }

            if (panel.name == "RevivePanel")
            {
                width = 880;
                height = 640;
            }

            if (panel.name == "ExitPanel")
            {
                width = 900;
                height = 570;
            }

            if (panel.name == "ResumePanel")
            {
                width = 980;
                height = 690;
            }

            if (panel.name == "CharacterPanel" || panel.name == "ChapterPanel")
            {
                width = 1540;
                height = 800;
            }

            if (panel.name == "CharacterProfilePanel")
            {
                width = 1220;
                height = 780;
            }

            if (GetComponent<BeachBreezeSkin>() != null)
            {
                width = 980;
                height = 620;
                if (panel.name == "PausePanel")
                {
                    width = 880;
                    height = 520;
                }

                if (panel.name == "RevivePanel" || panel.name == "CrystalConfirmation")
                {
                    width = 860;
                    height = 560;
                }

                if (panel.name == "SupplyPanel")
                {
                    width = 980;
                    height = 580;
                }

                if (panel.name == "AdPanel")
                {
                    width = 900;
                    height = 500;
                }
            }

            card.sizeDelta = new Vector2(Mathf.Min(width, lastSize.x * 0.92f), Mathf.Min(height, lastSize.y * 0.92f));
        }
    }
}
