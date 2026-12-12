namespace ApexPost.Api.DebugDemo;

/// <summary>A copy of one shipment lookup, kept "for troubleshooting".</summary>
public sealed record LookupSnapshot(string TrackingNumber, DateTimeOffset TakenAtUtc, byte[] Payload);

/// <summary>
/// WEEK 6 DEBUGGING DEMO (branch week6-debug-demo, never merged; DEBUG-DEMO.md): recent shipment lookups for support staff.
/// </summary>
public static class LookupSnapshots
{
    /// <summary>The most snapshots kept at once; older ones are dropped.</summary>
    public const int Capacity = 100;

    // FIXED (was investigation 3 on week6-debug-demo): the static list grew with every lookup and was a GC root for the life of the
    // process. Now it is a bounded buffer: at most Capacity snapshots, the oldest is dropped (and can be collected) for each new one.
    private static readonly Queue<LookupSnapshot> Snapshots = new(Capacity);
    private static readonly Lock Gate = new();

    public static int Count
    {
        get
        {
            lock (Gate)
            {
                return Snapshots.Count;
            }
        }
    }

    public static void Add(LookupSnapshot snapshot)
    {
        lock (Gate)
        {
            if (Snapshots.Count == Capacity)
                Snapshots.Dequeue();
            Snapshots.Enqueue(snapshot);
        }
    }
}
