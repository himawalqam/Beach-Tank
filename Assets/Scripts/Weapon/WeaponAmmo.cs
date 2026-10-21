using System;

/// <summary>
/// One finite ammunition ledger. Reload transfers bullets; it never creates them.
/// </summary>
public sealed class WeaponAmmo
{
    public const int ReserveLimit = 900;

    public int Capacity { get; private set; }
    public int Loaded { get; private set; }
    public int Reserve { get; private set; }

    public int Total => Loaded + Reserve;

    public bool CanReload => Loaded < Capacity && Reserve > 0;

    public void Reset(int capacity, int reserve)
    {
        Capacity = Math.Max(1, capacity);
        Loaded = Capacity;
        Reserve = Math.Max(0, Math.Min(ReserveLimit, reserve));
    }

    public void SetCapacity(int capacity)
    {
        Capacity = Math.Max(1, capacity);
        if (Loaded <= Capacity) return;
        Reserve += Loaded - Capacity;
        // Existing rounds are retained, never discarded by a stat reset.
        Loaded = Capacity;
    }

    public void Restore(int loaded, int reserve)
    {
        Loaded = Math.Max(0, Math.Min(Capacity, loaded));
        Reserve = Math.Max(0, Math.Min(ReserveLimit, reserve));
    }

    public bool SpendRound()
    {
        if (Loaded <= 0) return false;
        Loaded--;
        return true;
    }

    public int Reload(int maximum = int.MaxValue)
    {
        int transferred = Math.Min(Math.Max(0, maximum), Math.Min(Capacity - Loaded, Reserve));
        Loaded += transferred;
        Reserve -= transferred;
        return transferred;
    }

    public int AddReserve(int amount)
    {
        int added = (int)Math.Min(Math.Max(0L, (long)ReserveLimit - Reserve), Math.Max(0L, amount));
        Reserve += added;
        return added;
    }
}
