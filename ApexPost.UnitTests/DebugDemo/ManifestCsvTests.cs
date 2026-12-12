using ApexPost.Api.DebugDemo;

namespace ApexPost.UnitTests.DebugDemo;

/// <summary>
/// Branch week6-debug-demo (never merged; DEBUGGING-LOG.md investigation 2): the manifest export stays correct, and its memory
/// cost stays proportional to its size. The planted "csv +=" version allocated more than half a gigabyte for this input.
/// </summary>
public class ManifestCsvTests
{
    private static readonly DateOnly LastDay = new(2026, 12, 13);

    private static readonly ManifestCsv.Row[] Rows = Enumerable.Range(1, 50)
        .Select(number => new ManifestCsv.Row($"APX-{10000000 + number}", "Northvale", "InTransit"))
        .ToArray();

    [Fact]
    public void Every_shipment_appears_once_per_day_oldest_day_first()
    {
        var lines = ManifestCsv.Build(Rows, days: 90, LastDay).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(1 + 50 * 90, lines.Length);
        Assert.Equal(ManifestCsv.Header, lines[0]);
        Assert.Equal("2026-09-15,APX-10000001,Northvale,InTransit", lines[1]);
        Assert.Equal("2026-12-13,APX-10000050,Northvale,InTransit", lines[^1]);
    }

    [Fact]
    public void A_big_export_allocates_about_its_own_size_not_its_square()
    {
        ManifestCsv.Build(Rows, days: 2, LastDay);   // warm-up, so JIT work is not measured

        var before = GC.GetAllocatedBytesForCurrentThread();
        var csv = ManifestCsv.Build(Rows, days: 90, LastDay);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // 4 501 lines are about 0.4 MB of UTF-16 text; the StringBuilder version needs a few times that, "+=" needed > 500 MB.
        Assert.True(allocated < 8L * 1024 * 1024, $"allocated {allocated:N0} bytes for a CSV of {csv.Length:N0} characters");
    }
}
