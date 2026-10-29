using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Applies water optics to this camera only, then restores its rendering settings.
/// </summary>
[ExecuteAlways, RequireComponent(typeof(Camera)), DisallowMultipleComponent]
public sealed class BeachUnderwaterView : MonoBehaviour
{
    [SerializeField] private WaterRefugeZone waterZone;
    [SerializeField] private Volume optics;
    private Camera view;
    private UniversalAdditionalCameraData cameraData;
    private bool overriding;
    private CameraOverrideOption previousColorOption;
    private bool previousPostProcessing;
    private LayerMask previousVolumeMask;
    private bool previousOptics;
    private bool overridingOptics;

    public bool IsUnderwater { get; private set; }

    private void OnEnable()
    {
        view = GetComponent<Camera>();
        cameraData = GetComponent<UniversalAdditionalCameraData>();
        RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
        RenderPipelineManager.endCameraRendering += EndCameraRendering;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= EndCameraRendering;
        Restore();
        IsUnderwater = false;
    }

    private void BeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera != view) return;
        Restore();
        Vector3 surface;
        Vector3 position = camera.transform.position;
        IsUnderwater = waterZone != null && waterZone.ContainsFeet(position, true)
            && waterZone.TryGetSurfacePoint(position, out surface) && position.y < surface.y;
        if (!IsUnderwater) return;

        overriding = true;
        if (cameraData != null)
        {
            previousColorOption = cameraData.requiresColorOption;
            cameraData.requiresColorTexture = true;
        }
        if (optics != null && cameraData != null)
        {
            overridingOptics = true;
            previousOptics = optics.enabled;
            previousPostProcessing = cameraData.renderPostProcessing;
            previousVolumeMask = cameraData.volumeLayerMask;
            optics.enabled = true;
            cameraData.renderPostProcessing = true;
            cameraData.volumeLayerMask |= 1 << optics.gameObject.layer;
        }
    }

    private void EndCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera == view) Restore();
    }

    private void Restore()
    {
        if (!overriding) return;
        if (cameraData != null)
        {
            cameraData.requiresColorOption = previousColorOption;
            if (overridingOptics)
            {
                cameraData.renderPostProcessing = previousPostProcessing;
                cameraData.volumeLayerMask = previousVolumeMask;
            }
        }
        if (overridingOptics && optics != null)
        {
            optics.enabled = previousOptics;
        }
        overridingOptics = false;
        overriding = false;
    }
}
