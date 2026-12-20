using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Fictional sample data for <see cref="InMemoryShipmentDataService"/>: the six shipments the API seeds in Development
/// (APX-10000001 to APX-10000006, same names, cities and statuses) plus 18 more, so that paging and the filters have
/// something to show. No real people or addresses.
/// </summary>
internal static class SampleData
{
    private static readonly string[] ExtraNames =
    [
        "Gita Rao", "Hugo Brandt", "Ines Duarte", "Jonah Mills", "Kira Sato", "Leo Moretti",
        "Maya Fischer", "Nikhil Bose", "Olga Ivanova", "Pablo Ruiz", "Quinn Harper", "Rosa Lindqvist",
        "Samir Nasser", "Tara Doyle", "Umar Farooq", "Vera Novak", "Wen Zhao", "Yusuf Kaya"
    ];

    private static readonly string[] Cities = ["Brightport", "Northvale", "Southmere", "Eastbrook", "Westhaven"];

    public static (List<Shipment> Shipments, Dictionary<string, List<ShipmentScan>> Scans) Create(DateTimeOffset nowUtc)
    {
        var rows = new List<(string Tracking, string Name, string City, ShipmentStatus Status, double Weight, DateTimeOffset Created)>
        {
            ("APX-10000001", "Asha Verma", "Brightport", ShipmentStatus.Created, 2.5, nowUtc.AddHours(-1)),
            ("APX-10000002", "Ben Okafor", "Brightport", ShipmentStatus.Created, 2.5, nowUtc.AddHours(-3)),
            ("APX-10000003", "Chen Li", "Northvale", ShipmentStatus.PickedUp, 2.5, nowUtc.AddDays(-1)),
            ("APX-10000004", "Dana Petrova", "Northvale", ShipmentStatus.InTransit, 2.5, nowUtc.AddDays(-1).AddHours(-4)),
            ("APX-10000005", "Eli Santos", "Brightport", ShipmentStatus.OutForDelivery, 2.5, nowUtc.AddDays(-2)),
            ("APX-10000006", "Farah Haddad", "Southmere", ShipmentStatus.Delivered, 2.5, nowUtc.AddDays(-3))
        };

        var statuses = Enum.GetValues<ShipmentStatus>();
        for (var i = 0; i < ExtraNames.Length; i++)
        {
            rows.Add((
                $"APX-{10000007 + i}",
                ExtraNames[i],
                Cities[i % Cities.Length],
                statuses[i % statuses.Length],
                Math.Round(0.5 + (i * 0.75 % 12), 2),
                nowUtc.AddDays(-(i % 5)).AddHours(-(i % 7) - 0.5)));
        }

        var shipments = new List<Shipment>();
        var scans = new Dictionary<string, List<ShipmentScan>>();

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var courier = i % 2 == 0 ? "courier-007" : "courier-008";
            var history = ScansFor(row.Tracking, row.City, row.Name, row.Status, row.Created, courier, nowUtc);
            if (row.Tracking == "APX-10000004")
                history = ApiSeedScansForTenThousandFour(nowUtc);
            if (history.Count > 0)
                scans[row.Tracking] = history;

            var last = history.Count > 0 ? history[^1] : null;
            shipments.Add(new Shipment
            {
                TrackingNumber = row.Tracking,
                WeightKg = row.Weight,
                RecipientName = row.Name,
                RecipientPhone = "+44 20 7946 0000",
                RecipientAddress = $"{14 + i} Harbour Lane",
                RecipientCity = row.City,
                Status = row.Status,
                CreatedAtUtc = row.Created,
                UpdatedAtUtc = last?.ScannedAtUtc ?? row.Created,
                LatestScan = last is null
                    ? null
                    : new LatestScan { ScanType = last.ScanType, Location = last.Location, ScannedAtUtc = last.ScannedAtUtc }
            });
        }

        shipments.Sort((left, right) => string.CompareOrdinal(left.TrackingNumber, right.TrackingNumber));
        return (shipments, scans);
    }

    private static List<ShipmentScan> ScansFor(string tracking, string city, string recipient, ShipmentStatus status,
        DateTimeOffset createdAtUtc, string courier, DateTimeOffset nowUtc)
    {
        // Scan times follow the creation time, but never lie in the future (for shipments created today).
        DateTimeOffset At(double hoursAfterCreation, int step)
        {
            var time = createdAtUtc.AddHours(hoursAfterCreation);
            return time < nowUtc ? time : nowUtc.AddMinutes(-10 * (4 - step));
        }

        var scans = new List<ShipmentScan>();
        if (status >= ShipmentStatus.PickedUp)
            scans.Add(Scan(tracking, 1, ScanType.Pickup, courier, $"{city} depot", At(1, 1), "Picked up at the counter", null));
        if (status >= ShipmentStatus.InTransit)
            scans.Add(Scan(tracking, 2, ScanType.InTransit, courier, "Brightport hub", At(5, 2), null, null));
        if (status == ShipmentStatus.Delivered)
            scans.Add(Scan(tracking, 3, ScanType.Delivered, courier, $"{city}, front door", At(20, 3), null, recipient));
        if (status == ShipmentStatus.Failed)
            scans.Add(Scan(tracking, 3, ScanType.Failed, courier, $"{city}, front door", At(20, 3), "Nobody at home, card left", null));
        return scans;
    }

    // The two scans the API's DevelopmentData uploads for APX-10000004.
    private static List<ShipmentScan> ApiSeedScansForTenThousandFour(DateTimeOffset nowUtc) =>
    [
        new ShipmentScan
        {
            ScanId = "scan::11111111-1111-4111-8111-111111111111", ScanType = ScanType.Pickup, CourierId = "courier-007",
            Location = "Northvale depot", ScannedAtUtc = nowUtc.AddHours(-5), Notes = "Picked up at the counter"
        },
        new ShipmentScan
        {
            ScanId = "scan::22222222-2222-4222-8222-222222222222", ScanType = ScanType.InTransit, CourierId = "courier-007",
            Location = "Brightport hub", ScannedAtUtc = nowUtc.AddHours(-2)
        }
    ];

    private static ShipmentScan Scan(string tracking, int number, ScanType type, string courier, string location,
        DateTimeOffset scannedAtUtc, string? notes, string? signature) => new()
        {
            ScanId = $"scan::{tracking[4..]}-{number:0000}",
            ScanType = type,
            CourierId = courier,
            Location = location,
            ScannedAtUtc = scannedAtUtc,
            Notes = notes,
            RecipientSignatureName = signature
        };
}
