using UnityEngine;

public sealed class BeachOperationLabel : MonoBehaviour
{
    private void LateUpdate()
    {
        var camera = Camera.main;
        if (camera != null)
        {
            transform.rotation = camera.transform.rotation;
        }
    }
}
