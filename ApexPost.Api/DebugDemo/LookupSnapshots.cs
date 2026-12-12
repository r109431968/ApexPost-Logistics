namespace ApexPost.Api.DebugDemo;

/// <summary>A copy of one shipment lookup, kept "for troubleshooting".</summary>
public sealed record LookupSnapshot(string TrackingNumber, DateTimeOffset TakenAtUtc, byte[] Payload);

/// <summary>
/// WEEK 6 DEBUGGING DEMO (branch week6-debug-demo, never merged; DEBUG-DEMO.md): recent shipment lookups for support staff.
/// </summary>
public static class LookupSnapshots
{
    // MEMORY LEAK (planted for A4, investigation 3): a static field is a GC root for the whole life of the process, and nothing
    // ever removes an entry. Every lookup adds about 32 KB that can never be collected.
    private static readonly List<LookupSnapshot> Snapshots = [];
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
            Snapshots.Add(snapshot);
        }
    }
}
