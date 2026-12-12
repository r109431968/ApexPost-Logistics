using ApexPost.Api.DebugDemo;

namespace ApexPost.UnitTests.DebugDemo;

/// <summary>
/// Branch week6-debug-demo (never merged; DEBUGGING-LOG.md investigation 3): the lookup snapshots can no longer grow without
/// limit. The planted version kept every one of them (2 000 lookups = about 64 MB that the GC could never free).
/// </summary>
public class LookupSnapshotsTests
{
    [Fact]
    public void However_many_lookups_there_are_only_the_last_Capacity_snapshots_are_kept()
    {
        for (var i = 0; i < LookupSnapshots.Capacity * 20; i++)
            LookupSnapshots.Add(new LookupSnapshot("APX-10000004", DateTimeOffset.UnixEpoch.AddSeconds(i), new byte[16]));

        Assert.Equal(LookupSnapshots.Capacity, LookupSnapshots.Count);
    }
}
