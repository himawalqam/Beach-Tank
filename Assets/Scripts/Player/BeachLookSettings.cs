using UnityEngine;

public static class BeachLookSettings
{
    public static Vector2 Scale(Vector2 delta, float sensitivity, float aimSensitivity, bool aiming, bool invertY)
    {
        delta *= sensitivity * (aiming ? aimSensitivity : 1f);
        if (invertY)
        {
            delta.y = -delta.y;
        }

        return delta;
    }
}
