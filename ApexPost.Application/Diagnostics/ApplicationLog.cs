using Microsoft.Extensions.Logging;

namespace ApexPost.Application.Diagnostics;

/// <summary>Log messages of the use cases, generated at compile time ([LoggerMessage], Week 6 / CA1873). Event ids 4000-4099.</summary>
internal static partial class ApplicationLog
{
    [LoggerMessage(EventId = 4001, Level = LogLevel.Information,
        Message = "Scan batch for {TrackingNumber} from courier {CourierId}: {Received} received, {Accepted} accepted, {DuplicatesSkipped} duplicates skipped, {Rejected} rejected")]
    public static partial void ScanBatchStored(
        this ILogger logger, string trackingNumber, string courierId, int received, int accepted, int duplicatesSkipped, int rejected);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Warning,
        Message = "Scan batch for {TrackingNumber} from courier {CourierId} had rejected scans: {Received} received, {Accepted} accepted, {DuplicatesSkipped} duplicates skipped, {Rejected} rejected")]
    public static partial void ScanBatchWithRejections(
        this ILogger logger, string trackingNumber, string courierId, int received, int accepted, int duplicatesSkipped, int rejected);

    // The recipient's name and phone are in this event on purpose: it is the visible test of the safety net. The masking enricher
    // of ApexPost.Observability writes them as *** before any sink (console, JSON file, OTLP) sees them, because the property
    // names contain "recipientname" / "phone"; tracking number and city stay readable for support.
    [LoggerMessage(EventId = 4003, Level = LogLevel.Information,
        Message = "Shipment {TrackingNumber} created for {RecipientName}, {RecipientPhone}, in {RecipientCity}")]
    public static partial void ShipmentCreated(
        this ILogger logger, string trackingNumber, string recipientName, string recipientPhone, string recipientCity);
}
