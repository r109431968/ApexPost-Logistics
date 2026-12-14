using System.Diagnostics;

namespace ApexPost.Admin.Services;

/// <summary>
/// The Admin panel's custom spans (Week 6, A5). Every API call gets a span "ApexPost.Admin.&lt;operation&gt;"; the HttpClient span,
/// the API's request span and its SQL spans become its children through the W3C traceparent header, so one trace shows
/// Admin panel -> API -> SQL Server.
/// </summary>
public static class AdminTelemetry
{
    public const string SourceName = "ApexPost.Admin";

    public static readonly ActivitySource ActivitySource = new(SourceName, "1.0.0");
}
