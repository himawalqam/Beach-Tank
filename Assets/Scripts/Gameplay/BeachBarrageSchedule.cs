using UnityEngine;

/// <summary>
/// Short, bounded ground-strike sequence. The complete pattern is locked at Begin, never retargeted.
/// </summary>
public sealed class BeachBarrageSchedule
{
    public const int Capacity = 12;
    private readonly Vector3[] points = new Vector3[Capacity];
    private float clock;
    private float interval;
    private float warning;

    public int Count { get; private set; }
    public int Issued { get; private set; }
    public int Released { get; private set; }

    public bool Active => Released < Count;

    public Vector3 Point(int index) => points[index];

    public void Begin(Vector3 center, int count, float gap, float warningSeconds, float spread, float angle = 0f)
    {
        Count = Mathf.Clamp(count, 6, Capacity);
        Issued = Released = 0;
        clock = 0f;
        interval = Mathf.Clamp(gap, 0.1f, 0.3f);
        warning = Mathf.Max(0.65f, warningSeconds);
        points[0] = center;
        for (int i = 1; i < Count; i++)
        {
            float a = angle + i * 2.399963f;
            float radius = spread * Mathf.Sqrt((float)i / (Count - 1));
            points[i] = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
        }
    }

    public void Advance(float deltaTime)
    {
        if (Active)
        {
            clock += Mathf.Max(0f, deltaTime);
        }
    }

    public bool TryIssue(out int index, out Vector3 point)
    {
        index = Issued;
        point = Vector3.zero;
        if (Issued >= Count || clock < Issued * interval) return false;
        point = points[Issued++];
        return true;
    }

    public bool TryRelease(out int index, out Vector3 point)
    {
        index = Released;
        point = Vector3.zero;
        if (Released >= Issued || clock < warning + Released * interval) return false;
        point = points[Released++];
        return true;
    }

    public void Cancel()
    {
        Count = Issued = Released = 0;
    }
}
