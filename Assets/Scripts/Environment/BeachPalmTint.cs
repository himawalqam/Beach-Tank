using UnityEngine;

/// <summary>
/// Preserves painted tree tint on mesh instances without duplicating their shared material.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class BeachPalmTint : MonoBehaviour
{
    [SerializeField]
    private Color tint = Color.white;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private void OnEnable() => Apply();

    private void OnValidate() => Apply();

    public void Apply()
    {
        var block = new MaterialPropertyBlock();
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            var material = renderer.sharedMaterial;
            if (material == null || !material.HasProperty(BaseColor)) continue;
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColor, tint * material.GetColor(BaseColor));
            renderer.SetPropertyBlock(block);
        }
    }
}
