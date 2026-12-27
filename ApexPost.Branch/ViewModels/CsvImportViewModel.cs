using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC5, CSV bulk import:
/// <list type="number">
/// <item>Pick a .csv with FilePicker (file-type filters per platform).</item>
/// <item>Parse and check every row on the device; preview valid and invalid rows in a grouped CollectionView with the reason.</item>
/// <item>Import: create each valid row through the API, one after another, with progress ("7 of 12 imported") and Cancel
/// (the command's CancellationToken, cancelled by CancelImportCommand on a worker thread). Each 400 or 409 answer is shown against its row,
/// and the import goes on with the next row (decision D5).</item>
/// </list>
/// </summary>
public sealed partial class CsvImportViewModel : ViewModelBase
{
    private const long MaxFileBytes = 1024 * 1024;

    // FilePicker filters: Android filters by MIME type (some apps label CSV files text/plain), Windows by extension.
    private static readonly FilePickerFileType CsvFileType = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.Android] = new[] { "text/csv", "text/comma-separated-values", "application/csv", "text/plain" },
        [DevicePlatform.WinUI] = new[] { ".csv" }
    });

    private readonly IFilePicker _filePicker;
    private readonly CsvShipmentParser _parser;
    private readonly IShipmentDataService _data;

    public CsvImportViewModel(IFilePicker filePicker, CsvShipmentParser parser, IShipmentDataService data, AppSession session)
        : base(session)
    {
        _filePicker = filePicker;
        _parser = parser;
        _data = data;
        FileName = "No file chosen";
        ResultText = "";
    }

    /// <summary>The preview, grouped: "Ready to import" and "Will be skipped".</summary>
    public ObservableCollection<CsvRowGroup> Groups { get; } = [];

    [ObservableProperty]
    public partial string FileName { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    public partial int ValidCount { get; private set; }

    [ObservableProperty]
    public partial int InvalidCount { get; private set; }

    /// <summary>Rows sent so far ("{0} of {1} imported" with <see cref="ValidCount"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress))]
    public partial int Processed { get; private set; }

    [ObservableProperty]
    public partial int CreatedCount { get; private set; }

    [ObservableProperty]
    public partial int FailedCount { get; private set; }

    public double Progress => ValidCount == 0 ? 0 : (double)Processed / ValidCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PickFileCommand), nameof(ImportCommand), nameof(CancelImportCommand))]
    public partial bool IsImporting { get; private set; }

    private CancellationTokenSource? _importCancellation;

    [ObservableProperty]
    public partial string ResultText { get; private set; }

    /// <summary>
    /// Two-way bound to a Switch. Off (default, decision D5): a refused row is marked and the import goes on with the next
    /// row. On: the import stops at the first row the API refuses; the rows after it are marked "not sent".
    /// </summary>
    [ObservableProperty]
    public partial bool StopOnFirstRefusal { get; set; }

    public bool HasPreview => Groups.Count > 0;

    private bool CanPick() => !IsImporting;

    [RelayCommand(CanExecute = nameof(CanPick), AllowConcurrentExecutions = false)]
    private async Task PickFileAsync()
    {
        ClearError();
        FileResult? file;
        try
        {
            file = await MainThread.InvokeOnMainThreadAsync(() =>
                _filePicker.PickAsync(new PickOptions { PickerTitle = "Choose a shipments CSV file", FileTypes = CsvFileType }));
        }
        catch (FeatureNotSupportedException)
        {
            ShowError("Choosing files is not available on this device.");
            return;
        }
        if (file is null)
            return;

        string text;
        await using (var stream = await file.OpenReadAsync())
        {
            if (stream.CanSeek && stream.Length > MaxFileBytes)
            {
                ShowError("The file is larger than 1 MB. Split it into smaller files.");
                return;
            }
            using var reader = new StreamReader(stream);
            text = await reader.ReadToEndAsync();
        }

        FileName = file.FileName;
        var result = _parser.Parse(text);
        ShowPreview(result.Rows);
        if (result.FileError is { } fileError)
            ShowError(fileError);
        ResultText = result.FileError is null
            ? $"{ValidCount} row{(ValidCount == 1 ? "" : "s")} ready, {InvalidCount} will be skipped."
            : "";
    }

    private bool CanImport() => !IsImporting && ValidCount > 0 && Processed < ValidCount;

    /// <summary>
    /// Creates the valid rows through the API, one after another. The command's CancellationToken is linked to the one that
    /// <see cref="CancelImportCommand"/> cancels.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanImport), AllowConcurrentExecutions = false)]
    private async Task ImportAsync(CancellationToken commandToken)
    {
        ClearError();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(commandToken);
        _importCancellation = cancellation;
        var cancellationToken = cancellation.Token;
        IsImporting = true;
        var rows = Groups.SelectMany(group => group).Where(row => row.State == CsvRowState.Valid).ToList();
        try
        {
            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                row.State = CsvRowState.Importing;
                row.Message = "Sending…";
                try
                {
                    await _data.CreateShipmentAsync(row.Draft!, cancellationToken);
                    row.State = CsvRowState.Created;
                    row.Message = "Created";
                    CreatedCount++;
                }
                catch (DataServiceException) when (cancellationToken.IsCancellationRequested)
                {
                    // Android can report a cancelled request as a connection error: it is a cancellation, not a refusal.
                    throw new OperationCanceledException(cancellationToken);
                }
                catch (DataServiceException error) when (error.Kind == DataErrorKind.Unauthorized)
                {
                    row.State = CsvRowState.Failed;
                    row.Message = "Session expired";
                    Session.End(SessionEndReason.Expired);
                    return;
                }
                catch (DataServiceException error)
                {
                    row.State = CsvRowState.Failed;
                    row.Message = DescribeRefusal(error);
                    FailedCount++;
                }
                Processed++;

                if (StopOnFirstRefusal && row.State == CsvRowState.Failed)
                {
                    MarkNotSent(rows, "Not sent: the import stopped at the first refusal");
                    ResultText = $"Stopped at line {row.LineNumber}: {CreatedCount} created, 1 refused, the rest not sent.";
                    return;
                }
            }
            ResultText = $"Done: {CreatedCount} created, {FailedCount} refused by the API, {InvalidCount} skipped before sending.";
        }
        catch (Exception exception) when (exception is OperationCanceledException || cancellationToken.IsCancellationRequested)
        {
            // After Cancel, the HTTP stack can end the request in flight with an exception other than a cancellation
            // (that one escaped this method and crashed the app); with the token cancelled it is still the user's Cancel.
            MarkNotSent(rows, "Not sent: the import was cancelled");
            ResultText = $"Cancelled after {Processed} of {ValidCount}: {CreatedCount} created, {FailedCount} refused.";
        }
        catch (Exception exception)
        {
            // A command must never take the app down: an unexpected error ends the import and is shown.
            ErrorLog.Write("CSV import", exception);
            MarkNotSent(rows, "Not sent: the import stopped after an error");
            ShowError("The import stopped because of an unexpected error. The rows above it show what was done.");
        }
        finally
        {
            _importCancellation = null;
            IsImporting = false;
        }
    }

    private bool CanCancelImport() => IsImporting;

    /// <summary>
    /// Cancels the running import. The cancellation runs on a worker thread: cancelling an HTTP request closes its
    /// connection, and on Android that must not happen on the UI thread (it crashed the app when Cancel was tapped).
    /// The import itself stops on the UI thread, before the next row.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCancelImport))]
    private void CancelImport()
    {
        if (_importCancellation is not { } cancellation)
            return;
        _ = Task.Run(() =>
        {
            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The import finished in the meantime.
            }
            catch (AggregateException exception)
            {
                ErrorLog.Write("CSV import cancel", exception);
            }
        });
    }

    [RelayCommand(CanExecute = nameof(CanPick))]
    private void Clear()
    {
        Groups.Clear();
        ValidCount = InvalidCount = Processed = CreatedCount = FailedCount = 0;
        FileName = "No file chosen";
        ResultText = "";
        ClearError();
        OnPropertyChanged(nameof(HasPreview));
    }

    /// <summary>The API's answer for one row: the field messages of a 400, the ProblemDetails text of a 409.</summary>
    private static string DescribeRefusal(DataServiceException error) => error.Kind switch
    {
        DataErrorKind.Validation when error.FieldErrors.Count > 0 =>
            "400: " + string.Join(" ", error.FieldErrors.SelectMany(field => field.Value)),
        DataErrorKind.Conflict => "409: " + (error.Detail ?? error.UserMessage),
        _ => $"{(error.StatusCode is { } status ? $"{status}: " : "")}{error.UserMessage}"
    };

    private static void MarkNotSent(IEnumerable<CsvImportRow> rows, string message)
    {
        foreach (var row in rows.Where(row => row.State is CsvRowState.Valid or CsvRowState.Importing))
        {
            // The row that was being sent may have reached the API before the stop.
            row.Message = row.State == CsvRowState.Importing ? "Stopped while sending: check in Shipments whether it was created" : message;
            row.State = CsvRowState.Skipped;
        }
    }

    private void ShowPreview(IReadOnlyList<CsvImportRow> rows)
    {
        Groups.Clear();
        var valid = rows.Where(row => row.State == CsvRowState.Valid).ToList();
        var invalid = rows.Where(row => row.State == CsvRowState.Invalid).ToList();
        // Empty groups are left out, so a file with no data rows shows the EmptyView.
        if (valid.Count > 0)
            Groups.Add(new CsvRowGroup("Ready to import", valid));
        if (invalid.Count > 0)
            Groups.Add(new CsvRowGroup("Will be skipped", invalid));
        ValidCount = valid.Count;
        InvalidCount = invalid.Count;
        Processed = CreatedCount = FailedCount = 0;
        OnPropertyChanged(nameof(HasPreview));
        ImportCommand.NotifyCanExecuteChanged();
    }
}
