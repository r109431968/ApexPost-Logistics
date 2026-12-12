using System.Globalization;

namespace ApexPost.Api.DebugDemo;

/// <summary>
/// WEEK 6 DEBUGGING DEMO (branch week6-debug-demo, never merged; DEBUG-DEMO.md): the daily manifest export, one CSV line per
/// shipment per day.
/// </summary>
public static class ManifestCsv
{
    public const string Header = "Day,TrackingNumber,City,Status";

    public sealed record Row(string TrackingNumber, string City, string Status);

    public static string Build(IReadOnlyList<Row> rows, int days, DateOnly lastDay)
    {
        // PERFORMANCE BUG (planted for A4, investigation 2): "csv +=" in a loop. A .NET string cannot grow, so every line copies
        // the WHOLE text so far into a new string: n lines cost about n*n/2 characters of copying and garbage, and once the text
        // is over 85 000 bytes every copy lands on the Large Object Heap.
        var csv = Header + "\r\n";
        for (var day = days - 1; day >= 0; day--)
        {
            var date = lastDay.AddDays(-day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            foreach (var row in rows)
                csv += date + "," + row.TrackingNumber + "," + row.City + "," + row.Status + "\r\n";
        }

        return csv;
    }
}
