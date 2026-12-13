using System.Security.Claims;
using ApexPost.Observability.Masking;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Hosting;
using Serilog.Sinks.OpenTelemetry;

namespace ApexPost.Observability;

/// <summary>
/// Logging and telemetry for every ApexPost host, so the API, the Web app and the Admin panel follow the same conventions
/// (OBSERVABILITY.md):
/// <list type="bullet">
/// <item>Serilog: levels and sinks from the "Serilog" configuration section (Console + rolling JSON file), enriched with
/// Application, Environment, MachineName and, per request, CorrelationId / CourierId / UserRole. Secrets and personal data are masked.</item>
/// <item>OpenTelemetry: traces (ASP.NET Core, HttpClient, SQL Server, the custom "ApexPost.*" sources) and metrics
/// (ASP.NET Core, HttpClient, .NET runtime, the custom "ApexPost.*" meters).</item>
/// <item>When OpenTelemetry:OtlpEndpoint is set (launchSettings sets it to the local Aspire dashboard), logs, traces and metrics
/// are exported over OTLP. Tests do not set it, so they never try to reach a collector.</item>
/// </list>
/// </summary>
public static class ObservabilityExtensions
{
    /// <summary>Configuration key of the OTLP collector address, for example http://localhost:4317 (gRPC).</summary>
    public const string OtlpEndpointKey = "OpenTelemetry:OtlpEndpoint";

    /// <summary>Every ApexPost ActivitySource and Meter starts with this name (ApexPost.Parcels, ApexPost.Admin, ...).</summary>
    public const string ApexPostTelemetryPrefix = "ApexPost.*";

    /// <summary>The courier id claim of the API token (same value as ApiClaims.CourierId). A pseudonymous id, not personal data.</summary>
    public const string CourierIdClaim = "courierId";

    // Requests that are not worth a trace: health probes, static files and the Blazor circuit connection.
    private static readonly string[] UntracedPathPrefixes = ["/health", "/_framework", "/_blazor", "/_content", "/lib", "/css", "/favicon"];

    public static WebApplicationBuilder AddApexPostObservability(this WebApplicationBuilder builder, string serviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var configuration = builder.Configuration;
        var environmentName = builder.Environment.EnvironmentName;
        var otlpEndpoint = configuration[OtlpEndpointKey];
        Uri? otlpUri = string.IsNullOrWhiteSpace(otlpEndpoint) ? null : new Uri(otlpEndpoint);

        var loggerConfiguration = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", serviceName)
            .Enrich.WithProperty("Environment", environmentName)
            .Enrich.WithProperty("MachineName", Environment.MachineName)
            .Destructure.With<SensitiveDataDestructuringPolicy>()
            .Enrich.With<SensitiveDataMaskingEnricher>();   // last, so it also sees the properties added by the enrichers above

        if (otlpUri is not null)
        {
            loggerConfiguration.WriteTo.OpenTelemetry(options =>
            {
                options.Endpoint = otlpUri.OriginalString;
                options.Protocol = OtlpProtocol.Grpc;
                options.ResourceAttributes = new Dictionary<string, object> { ["service.name"] = serviceName };
            });
        }

        var serilog = loggerConfiguration.CreateLogger();

        // Serilog is the logging PROVIDER behind Microsoft.Extensions.Logging (not a replacement of the logger factory):
        // every ILogger<T> call goes to Serilog, and a provider that a test adds on purpose (the EF command counter of the Week 3
        // N+1 test) still receives its events. Serilog decides the levels (Serilog:MinimumLevel), so the factory lets everything
        // through to it. dispose: true flushes the file sink when the app stops.
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddSerilog(serilog, dispose: true);

        // What UseSerilogRequestLogging needs: the logger and the per-request diagnostic context.
        builder.Services.AddSingleton<Serilog.ILogger>(serilog);
        var diagnosticContext = new DiagnosticContext(serilog);
        builder.Services.AddSingleton(diagnosticContext);
        builder.Services.AddSingleton<IDiagnosticContext>(diagnosticContext);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName, serviceVersion: "6.0.0"))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(ApexPostTelemetryPrefix)
                    .AddAspNetCoreInstrumentation(options => options.Filter = IsTraced)
                    .AddHttpClientInstrumentation()
                    .AddSqlClientInstrumentation();
                if (otlpUri is not null)
                    tracing.AddOtlpExporter(options => options.Endpoint = otlpUri);
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(ApexPostTelemetryPrefix)
                    .AddMeter("System.Runtime")   // the .NET runtime's own metrics (GC, thread pool, exceptions)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();
                if (otlpUri is not null)
                    metrics.AddOtlpExporter(options => options.Endpoint = otlpUri);
            });

        return builder;
    }

    /// <summary>
    /// One structured log line per request (Serilog request logging), with the caller's role and courier id but never the
    /// query string, headers or body. 5xx and exceptions are Error, slow requests (over one second) are Warning.
    /// </summary>
    public static IApplicationBuilder UseApexPostRequestLogging(this IApplicationBuilder app)
    {
        var logger = app.ApplicationServices.GetService(typeof(Serilog.ILogger)) as Serilog.ILogger;
        app.UseSerilogRequestLogging(options =>
        {
            options.Logger = logger;
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0} ms";
            options.GetLevel = LevelFor;
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                diagnostics.Set("UserRole", RoleOf(context.User));
                var courierId = context.User.FindFirst(CourierIdClaim)?.Value;
                if (courierId is not null)
                    diagnostics.Set("CourierId", courierId);
            };
        });

        return app;
    }

    /// <summary>
    /// After authentication: adds the caller's courier id (pseudonymous, never a name) to every log line of the request.
    /// </summary>
    public static IApplicationBuilder UseApexPostUserLogContext(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var courierId = context.User.FindFirst(CourierIdClaim)?.Value;
            using (courierId is null ? null : Serilog.Context.LogContext.PushProperty("CourierId", courierId))
            {
                await next(context);
            }
        });

    /// <summary>
    /// The caller's role for the request log. Each identity names its own role claim: the API's JWTs keep the token's "role"
    /// (MapInboundClaims = false, RoleClaimType = "role"), the partner API-key handler uses ClaimTypes.Role. Looking only for
    /// ClaimTypes.Role logged every courier and admin as "anonymous".
    /// </summary>
    internal static string RoleOf(ClaimsPrincipal user)
    {
        foreach (var identity in user.Identities)
        {
            if (!identity.IsAuthenticated)
                continue;

            var role = identity.FindFirst(identity.RoleClaimType)?.Value;
            if (!string.IsNullOrEmpty(role))
                return role;
        }

        return "anonymous";
    }

    internal static LogEventLevel LevelFor(HttpContext context, double elapsedMilliseconds, Exception? exception)
    {
        if (exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
            return LogEventLevel.Error;

        return elapsedMilliseconds > 1000 ? LogEventLevel.Warning : LogEventLevel.Information;
    }

    internal static bool IsTraced(HttpContext context)
    {
        foreach (var prefix in UntracedPathPrefixes)
        {
            if (context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}
