using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace ApexPost.Observability;

/// <summary>
/// Gives every request a correlation id: a short, harmless incoming X-Correlation-Id is reused, otherwise the W3C trace id of the
/// request is used, so the id in the logs, the response header and the trace view are the same value. The id is added to every
/// log line of the request (Serilog LogContext), to the request span (tag apexpost.correlation_id) and to the response.
/// (ApexPost.Web keeps its Week 2 CorrelationIdMiddleware; this one serves the API and the Admin panel. Different names, because
/// the Web app uses both namespaces.)
/// </summary>
public sealed partial class TraceCorrelationMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    [GeneratedRegex(@"^[A-Za-z0-9\-_.]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeId();

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var id = SafeId().IsMatch(incoming)
            ? incoming
            : Activity.Current?.TraceId.ToHexString() ?? Guid.NewGuid().ToString("N");

        Activity.Current?.SetTag("apexpost.correlation_id", id);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", id))
        {
            await next(context);
        }
    }
}
