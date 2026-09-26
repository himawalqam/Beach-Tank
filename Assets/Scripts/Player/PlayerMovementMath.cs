using UnityEngine;

public static class PlayerMovementMath
{
    public static Vector3 CameraRelative(Vector2 input, Quaternion planarCameraRotation)
    {
        input = Vector2.ClampMagnitude(input, 1f);
        return planarCameraRotation * new Vector3(input.x, 0f, input.y);
    }

    public static Vector3 Accelerate(Vector3 velocity, Vector3 target, float acceleration, float deltaTime)
        => Vector3.MoveTowards(velocity, target, Mathf.Max(0f, acceleration) * Mathf.Max(0f, deltaTime));

    public static Vector3 AlongGround(Vector3 planarVelocity, Vector3 normal)
    {
        Vector3 tangent = Vector3.ProjectOnPlane(planarVelocity, normal);
        return tangent.sqrMagnitude > 0.0001f ? tangent.normalized * planarVelocity.magnitude : Vector3.zero;
    }
}
