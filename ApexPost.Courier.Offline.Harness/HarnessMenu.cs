using ApexPost.Courier.Offline.Domain;
using ApexPost.Courier.Offline.Storage;
using ApexPost.Courier.Offline.Sync;

namespace ApexPost.Courier.Offline.Harness;

/// <summary>The console menu of the offline harness (Week 4 Part A): one method per menu entry.</summary>
internal sealed class HarnessMenu(CouchbaseScanRepository repository, PendingScanMonitor monitor, OutboxService outbox)
{
    public async Task RunAsync()
    {
        while (true)
        {
            PrintMenu();
            var choice = Console.ReadLine()?.Trim();
            if (choice is null || choice == "6")
            {
                return;
            }

            try
            {
                await RunChoiceAsync(choice);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                Console.WriteLine($"Not done: {ex.Message}");
            }
        }
    }

    private void PrintMenu()
    {
        Console.WriteLine();
        Console.WriteLine($"=== ApexPost courier (offline) | pending scans: {monitor.PendingCount} ===");
        Console.WriteLine("1. Add Scan");
        Console.WriteLine("2. Find by Tracking Number");
        Console.WriteLine("3. List Pending");
        Console.WriteLine("4. Simulate Sync");
        Console.WriteLine("5. Delete Scan");
        Console.WriteLine("6. Exit");
        Console.WriteLine("7. (extra) Count Scans per Type for a Courier");
        Console.Write("Choose: ");
    }

    private async Task RunChoiceAsync(string choice)
    {
        switch (choice)
        {
            case "1":
                AddScan();
                break;
            case "2":
                FindByTracking();
                break;
            case "3":
                ListPending();
                break;
            case "4":
                await SimulateSyncAsync();
                break;
            case "5":
                DeleteScan();
                break;
            case "7":
                CountPerType();
                break;
            default:
                Console.WriteLine("Please choose 1 to 7.");
                break;
        }
    }

    private void AddScan()
    {
        var tracking = Ask("Tracking number (example APX-DEMO-0001; start with FAIL to see a rejected upload)");
        var typeText = Ask("Scan type (Pickup, InTransit, Delivered, Failed)", "Pickup");
        if (!Enum.TryParse<ScanType>(typeText, ignoreCase: true, out var scanType) || !Enum.IsDefined(scanType))
        {
            Console.WriteLine("Unknown scan type.");
            return;
        }

        var courier = Ask("Courier id", "COURIER-001");
        var location = Ask("Location", "Demo Depot, Springfield");
        var notes = Ask("Notes (optional)");

        var scan = repository.Create(ShipmentScan.CreatePending(tracking, scanType, courier, location, notes));
        Console.WriteLine($"Saved locally: {scan.Id} (syncStatus = {scan.SyncStatus})");
    }

    private void FindByTracking()
    {
        var tracking = Ask("Tracking number");
        var scans = repository.FindByTrackingNumber(tracking);
        Console.WriteLine($"{scans.Count} scan(s) for '{tracking}', oldest first:");
        foreach (var scan in scans)
        {
            PrintScan(scan);
        }

        Console.WriteLine();
        Console.WriteLine("Query plan (it should name idx_scan_trackingNumber):");
        Console.WriteLine(repository.ExplainFindByTrackingNumber());
    }

    private void ListPending()
    {
        var scans = repository.ListPending();
        Console.WriteLine($"{scans.Count} pending scan(s):");
        foreach (var scan in scans)
        {
            PrintScan(scan);
        }
    }

    private async Task SimulateSyncAsync()
    {
        Console.WriteLine("Uploading pending scans to the fake uploader...");
        var result = await outbox.ProcessPendingAsync();
        Console.WriteLine($"Attempted {result.Attempted}: Synced {result.Synced}, Failed {result.Failed}.");
    }

    private void DeleteScan()
    {
        var id = Ask("Scan id (scan::...)");
        Console.WriteLine(repository.Delete(id) ? $"Deleted {id}." : $"No scan with id {id}.");
    }

    private void CountPerType()
    {
        var courier = Ask("Courier id", "COURIER-001");
        var counts = repository.CountByScanType(courier);
        Console.WriteLine($"Scans per type for {courier}:");
        foreach (var scanType in Enum.GetValues<ScanType>())
        {
            Console.WriteLine($"  {scanType,-10} {counts.GetValueOrDefault(scanType)}");
        }
    }

    private static string Ask(string prompt, string? defaultValue = null)
    {
        Console.Write(defaultValue is null ? $"{prompt}: " : $"{prompt} [{defaultValue}]: ");
        var input = Console.ReadLine()?.Trim();
        return string.IsNullOrEmpty(input) ? defaultValue ?? string.Empty : input;
    }

    private static void PrintScan(ShipmentScan scan) =>
        Console.WriteLine(
            $"  {scan.Id} | {scan.TrackingNumber} | {scan.ScanType} | {scan.CourierId} | {scan.Location} | " +
            $"{scan.ScannedAtUtc:yyyy-MM-dd HH:mm:ss}Z | {scan.SyncStatus}" +
            (scan.Notes is null ? string.Empty : $" | {scan.Notes}"));
}
