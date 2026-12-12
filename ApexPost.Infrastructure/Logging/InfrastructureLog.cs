using ApexPost.Application.DTOs;
using Microsoft.Extensions.Logging;

namespace ApexPost.Infrastructure.Logging;

/// <summary>
/// Log messages of the Infrastructure layer, generated at compile time ([LoggerMessage]): no params array is built and nothing is
/// formatted when the level is switched off (Week 6, Sonar / CA1873). The templates are the same as before, so the structured
/// properties in the logs did not change. Event ids 2000-2099.
/// </summary>
internal static partial class InfrastructureLog
{
    [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "Notification {Kind}: {Title} - {Message}")]
    public static partial void NotificationSent(this ILogger logger, NotificationKind kind, string title, string message);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Set the demo password for {Count} staff accounts.")]
    public static partial void DemoPasswordsSet(this ILogger logger, int count);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information,
        Message = "Seeded {Branches} branches, {Staff} staff, {Products} products, {Zones} zones, {Stock} stock rows and {Transactions} transactions.")]
    public static partial void DemoDataSeeded(this ILogger logger, int branches, int staff, int products, int zones, int stock, int transactions);
}
