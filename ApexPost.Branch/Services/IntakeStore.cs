using System.Text.Json;
using System.Text.Json.Serialization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Intake records on the device (UC2, UC7). The API cannot store them (no intake or photo endpoint), so they are kept in
/// AppDataDirectory/intake/records.json, next to the photos in AppDataDirectory/photos. One record per shipment: receiving a
/// parcel again replaces the old record and deletes its old photo. Records older than the number of days in Settings are
/// deleted with their photos at start-up (decision D2), and so are photos that were never saved with an intake.
/// </summary>
public sealed class IntakeStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IFileSystem _fileSystem;
    private readonly AppSettings _settings;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<IntakeRecord>? _records;

    public IntakeStore(IFileSystem fileSystem, AppSettings settings)
    {
        _fileSystem = fileSystem;
        _settings = settings;
    }

    private string FilePath => Path.Combine(_fileSystem.AppDataDirectory, "intake", "records.json");

    public async Task<IntakeRecord?> GetForShipmentAsync(string trackingNumber)
    {
        var records = await LoadAsync();
        return records.LastOrDefault(record => string.Equals(record.TrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The records received on one local day, oldest first (UC7).</summary>
    public async Task<IReadOnlyList<IntakeRecord>> GetForDayAsync(DateTime day)
    {
        var records = await LoadAsync();
        return records
            .Where(record => record.ReceivedAt.ToLocalTime().Date == day.Date)
            .OrderBy(record => record.ReceivedAt)
            .ToList();
    }

    public async Task SaveAsync(IntakeRecord record)
    {
        await _gate.WaitAsync();
        try
        {
            var records = await LoadUnsafeAsync();
            foreach (var old in records.Where(r => string.Equals(r.TrackingNumber, record.TrackingNumber, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (old.PhotoPath != record.PhotoPath)
                    PhotoService.Delete(old.PhotoPath);
                records.Remove(old);
            }
            records.Add(record);
            await WriteUnsafeAsync(records);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteExpiredAsync()
    {
        try
        {
            await _gate.WaitAsync();
            try
            {
                var limit = DateTimeOffset.Now.AddDays(-_settings.PhotoKeepDays);
                var records = await LoadUnsafeAsync();
                var expired = records.Where(record => record.ReceivedAt < limit).ToList();
                foreach (var record in expired)
                {
                    PhotoService.Delete(record.PhotoPath);
                    records.Remove(record);
                }
                if (expired.Count > 0)
                    await WriteUnsafeAsync(records);

                // Photos taken but never saved with an intake (the user left the page): deleted after a day.
                var photoFolder = Path.Combine(_fileSystem.AppDataDirectory, "photos");
                if (Directory.Exists(photoFolder))
                {
                    var kept = records.Select(record => record.PhotoPath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
                    foreach (var file in Directory.EnumerateFiles(photoFolder))
                    {
                        if (!kept.Contains(file) && File.GetLastWriteTime(file) < DateTime.Now.AddDays(-1))
                            PhotoService.Delete(file);
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception exception)
        {
            ErrorLog.Write("Intake clean-up", exception);
        }
    }

    private async Task<List<IntakeRecord>> LoadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return [.. await LoadUnsafeAsync()];
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<IntakeRecord>> LoadUnsafeAsync()
    {
        if (_records is not null)
            return _records;
        if (!File.Exists(FilePath))
            return _records = [];
        try
        {
            await using var stream = File.OpenRead(FilePath);
            _records = await JsonSerializer.DeserializeAsync<List<IntakeRecord>>(stream, JsonOptions) ?? [];
        }
        catch (JsonException exception)
        {
            // A damaged file must not stop the counter: keep a copy for diagnosis and start again.
            ErrorLog.Write("Intake records", exception);
            File.Copy(FilePath, FilePath + ".broken", overwrite: true);
            _records = [];
        }
        return _records;
    }

    private async Task WriteUnsafeAsync(List<IntakeRecord> records)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporary = FilePath + ".tmp";
        await using (var stream = File.Create(temporary))
            await JsonSerializer.SerializeAsync(stream, records, JsonOptions);
        File.Move(temporary, FilePath, overwrite: true);
        _records = records;
    }
}
