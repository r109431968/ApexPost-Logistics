namespace ApexPost.Api.Errors;

/// <summary>Log messages of the API, generated at compile time ([LoggerMessage], Week 6 / CA1873). Event ids 1000-1099.</summary>
internal static partial class ApiLog
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "Unhandled exception on {Method} {Path}")]
    public static partial void UnhandledException(this ILogger logger, Exception exception, string method, string? path);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Handled {Status} on {Method} {Path}: {Message}")]
    public static partial void HandledException(this ILogger logger, int status, string method, string? path, string message);
}
