using UnityEngine;

/// <summary>Presentation-only recoil; offsets never become stored look input or shot spread.</summary>
public struct BeachRecoilSpring
{
    public Vector3 Offset { get; private set; }

    private Vector3 velocity;

    public void Kick(Vector3 impulse, Vector3 limit)
    {
        Vector3 next = Offset + impulse;
        Offset = new Vector3(
            Mathf.Clamp(next.x, -Mathf.Abs(limit.x), Mathf.Abs(limit.x)),
            Mathf.Clamp(next.y, -Mathf.Abs(limit.y), Mathf.Abs(limit.y)),
            Mathf.Clamp(next.z, -Mathf.Abs(limit.z), Mathf.Abs(limit.z))
        );
        velocity = Vector3.zero;
    }

    public void Step(float deltaTime, float returnSpeed)
    {
        if (deltaTime <= 0f) return;
        // Exact critically damped return: equal elapsed time produces equal decay at every frame rate.
        float speed = Mathf.Max(0.01f, returnSpeed);
        float decay = Mathf.Exp(-speed * deltaTime);
        Vector3 coefficient = velocity + Offset * speed;
        Offset = (Offset + coefficient * deltaTime) * decay;
        velocity = (velocity - coefficient * (speed * deltaTime)) * decay;
        if (Offset.sqrMagnitude < 0.0000000001f && velocity.sqrMagnitude < 0.00000001f)
        {
            Reset();
        }
    }

    public void Reset()
    {
        Offset = velocity = Vector3.zero;
    }
}

public readonly struct BeachRecoilProfile
{
    // x = upward angle in degrees, y = sideways angle, z = backward distance in metres.
    public readonly Vector3 Camera;
    public readonly Vector3 Weapon;

    public BeachRecoilProfile(Vector3 camera, Vector3 weapon)
    {
        Camera = camera * 0.65f;
        Weapon = weapon;
    }
}

public static class BeachRecoil
{
    public static readonly Vector3 CameraLimit = new Vector3(3.6f, 1.3f, 0.12f);
    public static readonly Vector3 WeaponLimit = new Vector3(13f, 4f, 0.14f);

    private static readonly BeachRecoilProfile[] profiles = {
        new BeachRecoilProfile(new Vector3(1.05f, 0.28f, 0.035f), new Vector3(3.6f, 0.45f, 0.045f)),
        new BeachRecoilProfile(new Vector3(0.55f, 0.35f, 0.025f), new Vector3(2.3f, 0.65f, 0.032f)),
        new BeachRecoilProfile(new Vector3(2.5f, 0.65f, 0.085f), new Vector3(9f, 1.1f, 0.10f)),
        new BeachRecoilProfile(new Vector3(1.9f, 0.22f, 0.065f), new Vector3(6.8f, 0.35f, 0.075f)),
        new BeachRecoilProfile(new Vector3(1.25f, 0.18f, 0.045f), new Vector3(4.8f, 0.3f, 0.055f)),
        new BeachRecoilProfile(new Vector3(1.3f, 0.38f, 0.05f), new Vector3(4.3f, 0.6f, 0.06f))
    };

    public static BeachRecoilProfile ForWeapon(int weapon) => profiles[Mathf.Clamp(weapon, 0, profiles.Length - 1)];
}
