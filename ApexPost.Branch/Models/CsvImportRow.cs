using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.Models;

/// <summary>Where a CSV row is: checked on the device first, then sent to the API (UC5).</summary>
public enum CsvRowState
{
    /// <summary>Passed the device checks; waiting to be imported.</summary>
    Valid,

    /// <summary>Failed a device check; never sent to the API.</summary>
    Invalid,

    /// <summary>Being sent to the API now.</summary>
    Importing,

    /// <summary>The API created the shipment.</summary>
    Created,

    /// <summary>The API refused it (400 or 409), or the request failed.</summary>
    Failed,

    /// <summary>Not sent, because the import was cancelled.</summary>
    Skipped
}

/// <summary>One data row of the imported CSV file. Observable, because its state and message change during the import.</summary>
public sealed partial class CsvImportRow : ObservableObject
{
    public CsvImportRow(int lineNumber, string trackingNumber, ShipmentDraft? draft, CsvRowState state, string message)
    {
        LineNumber = lineNumber;
        TrackingNumber = trackingNumber;
        Draft = draft;
        State = state;
        Message = message;
    }

    /// <summary>The line in the file (the header is line 1).</summary>
    public int LineNumber { get; }

    public string TrackingNumber { get; }

    /// <summary>The shipment to create; null for an invalid row.</summary>
    public ShipmentDraft? Draft { get; }

    public string Summary => Draft is { } draft
        ? $"{draft.RecipientName}, {draft.RecipientCity} · {draft.WeightKg:0.##} kg"
        : "";

    [ObservableProperty]
    public partial CsvRowState State { get; set; }

    /// <summary>Why the row is invalid, or the API's answer for this row.</summary>
    [ObservableProperty]
    public partial string Message { get; set; }
}

/// <summary>A group of the grouped CollectionView ("Ready to import", "Will be skipped").</summary>
public sealed class CsvRowGroup : ObservableCollection<CsvImportRow>
{
    public CsvRowGroup(string name, IEnumerable<CsvImportRow> rows)
        : base(rows)
    {
        Name = name;
    }

    public string Name { get; }

    public string Title => $"{Name} ({Count})";
}
