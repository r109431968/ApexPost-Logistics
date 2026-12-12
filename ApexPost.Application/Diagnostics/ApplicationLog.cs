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
}
