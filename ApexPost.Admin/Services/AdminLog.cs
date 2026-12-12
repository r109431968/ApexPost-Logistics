using ApexPost.Admin.Auth;

namespace ApexPost.Admin.Services;

/// <summary>Log messages of the Admin panel, generated at compile time ([LoggerMessage]). Event ids 5000-5099. No names, no tokens.</summary>
internal static partial class AdminLog
{
    [LoggerMessage(EventId = 5001, Level = LogLevel.Information, Message = "Admin panel sign-in: role {UserRole}, session ends at {ExpiresAtUtc}")]
    public static partial void SignedIn(this ILogger logger, string userRole, DateTimeOffset expiresAtUtc);

    [LoggerMessage(EventId = 5002, Level = LogLevel.Information, Message = "Admin panel sign-out: {SignOutReason}")]
    public static partial void SignedOut(this ILogger logger, SignOutReason signOutReason);

    [LoggerMessage(EventId = 5003, Level = LogLevel.Information, Message = "Admin panel session expired; the user is sent to the sign-in page")]
    public static partial void SessionExpired(this ILogger logger);

    [LoggerMessage(EventId = 5004, Level = LogLevel.Debug, Message = "Browser session storage is not available")]
    public static partial void StorageUnavailable(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 5005, Level = LogLevel.Warning, Message = "API call {Operation} failed with {StatusCode}: {ProblemTitle}")]
    public static partial void ApiCallFailed(this ILogger logger, string operation, int statusCode, string problemTitle);

    [LoggerMessage(EventId = 5006, Level = LogLevel.Error, Message = "API call {Operation} could not reach the API")]
    public static partial void ApiUnreachable(this ILogger logger, Exception exception, string operation);

    [LoggerMessage(EventId = 5007, Level = LogLevel.Warning, Message = "API call {Operation} timed out")]
    public static partial void ApiTimedOut(this ILogger logger, string operation);
}
