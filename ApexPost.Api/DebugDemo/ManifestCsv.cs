using System.Globalization;
using System.Text;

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
        // FIXED (was investigation 2 on week6-debug-demo): one StringBuilder that grows in chunks, so every character is copied
        // about once, instead of "csv +=" copying the whole text again for every line (n*n/2 copying, Large Object Heap churn).
        var csv = new StringBuilder(capacity: (rows.Count * days + 1) * 48);
        csv.Append(Header).Append("\r\n");
        for (var day = days - 1; day >= 0; day--)
        {
            var date = lastDay.AddDays(-day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            foreach (var row in rows)
                csv.Append(date).Append(',').Append(row.TrackingNumber).Append(',').Append(row.City).Append(',').Append(row.Status).Append("\r\n");
        }

        return csv.ToString();
    }
}
