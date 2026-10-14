using UnityEngine;

/// <summary>Mobile cards in reference units; CanvasScaler owns the root scale.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class BeachHUDLayout : MonoBehaviour
{
    [SerializeField] private Vector2 pausePosition = new Vector2(-70,-147);
    [SerializeField] private float waterRecoveryGap = 26;
    private RectTransform safe, hud;
    private Vector2 lastSize;
    private void OnEnable()
    {
        safe = transform.Find("SafeArea") as RectTransform;
        hud = safe != null ? safe.Find("GameplayHUD") as RectTransform : null;
        lastSize = Vector2.zero;
    }
    private void LateUpdate()
    {
        if (safe == null || hud == null || safe.rect.size == lastSize || safe.rect.width <= 0f) return;
        lastSize = safe.rect.size;
        float missionWidth = Mathf.Min(880f, lastSize.x * .60f);
        Box(hud.Find("WaveBackdrop"), new Vector2(.5f,1), new Vector2(0,-95), new Vector2(missionWidth,162));
        Box(hud.Find("Wave"), new Vector2(.5f,1), new Vector2(0,-52), new Vector2(missionWidth-48,54));
        Box(hud.Find("Encounter"), new Vector2(.5f,1), new Vector2(0,-120), new Vector2(missionWidth-48,74));
        float dock = Mathf.Min(520f, lastSize.x * .36f);
        float leftWidth = (dock-14f)*.46f, rightWidth=(dock-14f)*.54f;
        Box(hud.Find("HealthPanel"), new Vector2(.5f,0), new Vector2(-dock*.5f+leftWidth*.5f,78), new Vector2(leftWidth,104));
        Box(hud.Find("CombatHUD"), new Vector2(.5f,0), new Vector2(dock*.5f-rightWidth*.5f,78), new Vector2(rightWidth,104));
        Box(hud.Find("AdventureHUD/ProgressPanel"), new Vector2(.5f,0), new Vector2(0,151), new Vector2(dock,28));
        Box(hud.Find("AdventureHUD/XPTrack"), new Vector2(.5f,0), new Vector2(0,178), new Vector2(dock,7));
        Box(hud.Find("WaterRecoveryIcon"), new Vector2(.5f,0), new Vector2(-dock*.5f-waterRecoveryGap,78),new Vector2(38,38));
        float energyWidth = Mathf.Min(320f,(lastSize.x-dock)*.5f-120f);
        Box(hud.Find("AbilityEnergy"),Vector2.zero,new Vector2(36f+energyWidth*.5f,57),new Vector2(energyWidth,110));
        Box(hud.Find("RefillAmmo"),Vector2.zero,new Vector2(146f,159f),new Vector2(220f,66f));
        float walletWidth=Mathf.Min(200f,lastSize.x*.14f);
        Box(safe.Find("WalletBackdrop"),Vector2.one,new Vector2(-walletWidth*.5f-20,-49),new Vector2(walletWidth,70));
        Box(safe.Find("Wallet"),Vector2.one,new Vector2(-walletWidth*.5f-20,-49),new Vector2(walletWidth-20,60));
        Box(hud.Find("Pause"),Vector2.one,pausePosition,new Vector2(104,104));
        Box(hud.Find("CollectSupply"),new Vector2(.5f,0),new Vector2(0,259),new Vector2(320,100));
        Box(hud.Find("InteractionBackdrop"),new Vector2(.5f,0),new Vector2(0,304),new Vector2(540,202));
        Box(hud.Find("SupplyHint"),new Vector2(.5f,0),new Vector2(0,350),new Vector2(540,64));
        Box(hud.Find("AdventureHUD/Feedback"),new Vector2(.5f,1),new Vector2(0,-211),new Vector2(Mathf.Min(740,lastSize.x*.55f),48));
    }
    private static void Box(Transform item, Vector2 anchor, Vector2 position, Vector2 size)
    {
        if (item == null) return;
        var rect=(RectTransform)item;
        rect.anchorMin=rect.anchorMax=anchor; rect.pivot=new Vector2(.5f,.5f);
        rect.sizeDelta=size; rect.anchoredPosition=position;
    }
}
