using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>One line of the summary: how many parcels arrived in one condition.</summary>
public sealed record ConditionCount(ParcelCondition Condition, int Count);

/// <summary>
/// UC7, end-of-day report: the intake records of the chosen day (time, tracking number, condition, location, photo yes or
/// no), a summary first (count by condition), then "Export CSV" with the Toolkit FileSaver, which lets the user choose where
/// the file goes (Android: the system's save dialog; Windows: a Save As dialog).
/// </summary>
public sealed partial class DayReportViewModel : ViewModelBase
{
    private readonly IntakeStore _store;
    private readonly IFileSaver _fileSaver;

    public DayReportViewModel(AppSession session, IntakeStore store, IFileSaver fileSaver)
        : base(session)
    {
        _store = store;
        _fileSaver = fileSaver;
        Day = DateTime.Today;
        Summary = "";
    }

    /// <summary>Two-way bound to the DatePicker; changing the day reloads the report.</summary>
    [ObservableProperty]
    public partial DateTime Day { get; set; }

    partial void OnDayChanged(DateTime value) => _ = LoadAsync();

    public DateTime Today => DateTime.Today;

    public ObservableCollection<IntakeRecord> Records { get; } = [];

    public ObservableCollection<ConditionCount> Counts { get; } = [];

    [ObservableProperty]
    public partial string Summary { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSavedFile))]
    public partial string? SavedFilePath { get; private set; }

    public bool HasSavedFile => !string.IsNullOrEmpty(SavedFilePath);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial bool HasRecords { get; private set; }

    [RelayCommand]
    private Task AppearingAsync() => LoadAsync();

    [RelayCommand(CanExecute = nameof(HasRecords), AllowConcurrentExecutions = false)]
    private async Task ExportAsync(CancellationToken cancellationToken)
    {
        ClearError();
        var fileName = $"apexpost-intake-{Day:yyyy-MM-dd}.csv";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(BuildCsv()));
        try
        {
            var result = await _fileSaver.SaveAsync(fileName, stream, cancellationToken);
            if (result.IsSuccessful)
                SavedFilePath = result.FilePath;
            else if (result.Exception is not null and not OperationCanceledException)
                ShowError($"The file was not saved: {result.Exception.Message}");
        }
        catch (OperationCanceledException)
        {
            // The user closed the save dialog.
        }
    }

    private async Task LoadAsync()
    {
        SavedFilePath = null;
        var records = await _store.GetForDayAsync(Day);
        Records.Clear();
        foreach (var record in records)
            Records.Add(record);

        Counts.Clear();
        foreach (var condition in Enum.GetValues<ParcelCondition>())
            Counts.Add(new ConditionCount(condition, records.Count(record => record.Condition == condition)));

        HasRecords = records.Count > 0;
        var withPhoto = records.Count(record => record.HasPhoto);
        var withLocation = records.Count(record => record.HasLocation);
        Summary = records.Count == 0
            ? $"No parcels were received on {Day:dd MMM yyyy}."
            : $"{records.Count} parcel{(records.Count == 1 ? "" : "s")} received on {Day:dd MMM yyyy} · {withPhoto} with a photo · {withLocation} with a location";
    }

    /// <summary>One line per intake. Commas, quotes and line breaks inside a value are quoted (RFC 4180).</summary>
    private string BuildCsv()
    {
        var csv = new StringBuilder();
        csv.AppendLine("Time,TrackingNumber,City,Condition,Latitude,Longitude,AccuracyMetres,LastKnownLocation,Photo,LabelChecked,ReceivedBy,Notes");
        foreach (var r in Records)
        {
            csv.AppendLine(string.Join(",",
                r.ReceivedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Quote(r.TrackingNumber),
                Quote(r.RecipientCity ?? ""),
                r.Condition,
                r.Latitude?.ToString("F6", CultureInfo.InvariantCulture) ?? "",
                r.Longitude?.ToString("F6", CultureInfo.InvariantCulture) ?? "",
                r.AccuracyMetres?.ToString("F0", CultureInfo.InvariantCulture) ?? "",
                r.HasLocation ? (r.LocationFromLastKnown ? "yes" : "no") : "",
                r.HasPhoto ? "yes" : "no",
                r.LabelChecked ? "yes" : "no",
                Quote(r.ReceivedBy),
                Quote(r.Notes ?? "")));
        }
        return csv.ToString();
    }

    private static string Quote(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
