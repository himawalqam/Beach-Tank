using UnityEngine;

/// <summary>
/// Input-driven first-run guidance. The opening is safe until movement and camera controls are understood.
/// </summary>
public sealed class BeachOnboarding
{
    public int Step { get; private set; } = 4;

    private Vector3 origin;
    private float look;
    private float finishClock;
    private int startingShots;

    public bool Complete => Step >= 4;

    public bool BlocksArrivals => Step < 2;

    public string Prompt => Step == 0 ? "左下摇杆移动 · 向前走 3 米" : Step == 1 ? "滑动右侧空白区域 · 转动视角" : Step == 2 ? "敌人从橙色入口出现 · 按住开火" : Step == 3 ? "躲开橙色弹道 · 走向蓝色任务光圈" : null;

    public void Begin(Vector3 position, int shots)
    {
        origin = position;
        startingShots = shots;
        look = finishClock = 0;
        Step = 0;
    }

    public void Skip()
    {
        Step = 4;
    }

    public void Tick(float dt, Vector3 position, Vector2 lookDegrees, bool aiming, int shots)
    {
        if (dt <= 0 || Complete) return;
        if (Step == 0)
        {
            Vector3 delta = position - origin;
            delta.y = 0;
            if (delta.sqrMagnitude >= 9f)
            {
                Step = 1;
            }
        }
        else if (Step == 1)
        {
            look += lookDegrees.magnitude;
            if (look >= 18f || aiming)
            {
                Step = 2;
            }
        }
        else if (Step == 2)
        {
            if (shots > startingShots)
            {
                Step = 3;
            }
        }
        else
        {
            finishClock += dt;
            if (finishClock >= 7f)
            {
                Step = 4;
            }
        }
    }
}
