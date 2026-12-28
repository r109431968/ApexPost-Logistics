using System.Text.Json.Serialization;

namespace ApexPost.Branch.Models;

/// <summary>The parcel's condition when it is received at the counter (UC2).</summary>
public enum ParcelCondition
{
    Good,
    Damaged,
    Wet,
    Opened
}

/// <summary>
/// A counter intake (UC2): who received which parcel, in what condition, where and when, with an optional photo.
/// The API has no endpoint for this (no photo upload, no intake), so the record and the photo stay on the device:
/// records in AppDataDirectory/intake/records.json, photos in AppDataDirectory/photos/ (see IntakeStore).
/// </summary>
public sealed class IntakeRecord
{
    public required string Id { get; init; }

    public required string TrackingNumber { get; init; }

    public string? RecipientCity { get; init; }

    public ParcelCondition Condition { get; init; }

    public string? Notes { get; init; }

    /// <summary>Full path of the saved photo under AppDataDirectory, or null.</summary>
    public string? PhotoPath { get; init; }

    public long? PhotoBytes { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    public double? AccuracyMetres { get; init; }

    public DateTimeOffset? LocationTime { get; init; }

    /// <summary>True when the position is the device's last known location, not a fresh fix (decision D3).</summary>
    public bool LocationFromLastKnown { get; init; }

    /// <summary>True when the scanned label matched the tracking number (scanner?purpose=intake).</summary>
    public bool LabelChecked { get; init; }

    public DateTimeOffset ReceivedAt { get; init; }

    public string ReceivedBy { get; init; } = "";

    [JsonIgnore]
    public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath);

    [JsonIgnore]
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    [JsonIgnore]
    public bool HasLocation => Latitude is not null && Longitude is not null;

    /// <summary>For the coordinates converter ("18.5204° N, 73.8567° E").</summary>
    [JsonIgnore]
    public Location? Position => HasLocation ? new Location(Latitude!.Value, Longitude!.Value) : null;
}
