namespace ApexPost.Web.Middleware;

/// <summary>Log messages of the Web app, generated at compile time ([LoggerMessage], Week 6 / CA1873). Event ids 3000-3099.</summary>
internal static partial class WebLog
{
    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms")]
    public static partial void RequestFinished(this ILogger logger, string method, string path, int statusCode, long elapsedMs);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Information, Message = "Business error {Status}: {Message}")]
    public static partial void BusinessError(this ILogger logger, int status, string message);
}
