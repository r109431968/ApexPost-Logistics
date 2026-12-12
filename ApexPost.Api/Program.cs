using System.Text.Json.Serialization;
using ApexPost.Api.Composition;
using ApexPost.Api.Development;
using ApexPost.Api.Errors;
using ApexPost.Api.Security;
using ApexPost.Observability;

// Minimal hosting: this file is only the composition root and the request pipeline. There is no Startup class.
var builder = WebApplication.CreateBuilder(args);

// Week 6 (A5): Serilog structured logging with masking + OpenTelemetry traces and metrics (see OBSERVABILITY.md).
builder.AddApexPostObservability("apexpost-api");

// A scoped service captured by a singleton fails when the app starts, not in production.
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

builder.Services.AddApexPostApi();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // Enums are written and read as text ("InTransit"). Version 1 DTOs expose the status as a number on purpose (see VERSIONING.md).
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// The OpenAPI generator reads these (minimal API) JSON options, not the MVC ones above, so the enum converter is added here too.
// Strict numbers: otherwise the generator describes every number as "number or string".
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

builder.Services.AddApexPostVersioning();   // /api/v1/... and /api/v2/...
builder.Services.AddApexPostOpenApi();      // one OpenAPI document per version, built by the .NET generator

// Who may call what: JWT bearer for couriers and admins, an API key for the partner route (see SECURITY.md).
builder.Services.AddApexPostSecurity(builder.Configuration, builder.Environment);

// HTTPS only: plain http is redirected (308, method and body are kept) and browsers are told to stay on https (HSTS).
// Behind a reverse proxy set ASPNETCORE_HTTPS_PORT (and forward the original scheme) so the redirect knows the https port.
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});
builder.Services.AddHttpsRedirection(options => options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect);

// Every error, from validation (400) to a crash (500), is returned as application/problem+json.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var app = builder.Build();

app.UseMiddleware<TraceCorrelationMiddleware>();     // first, so every later log line has the correlation id (= trace id unless sent)

// So every response gets the browser protection headers, including errors and 401/403 (Week 6, see SECURITY-FINDINGS.md).
app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseApexPostRequestLogging();                  // one structured line per request, written after the exception handler below

app.UseExceptionHandler();   // IExceptionHandler: turns exceptions into ProblemDetails
app.UseStatusCodePages();    // bodyless 404/415/... also become ProblemDetails

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.UseHttpsRedirection();
app.UseRateLimiter();        // limits the sign-in endpoint
app.UseAuthentication();     // reads the Bearer token (or the API key on the partner route)
app.UseApexPostUserLogContext();   // adds the caller's courier id to the log lines of the request
app.UseAuthorization();      // roles, policies and the fallback "must be signed in" rule
app.MapControllers();

if (app.Services.GetRequiredService<JwtSettings>().KeyIsEphemeral)
{
    app.Logger.LogWarning(
        "Auth:Jwt:SigningKey is not set, so a random key was made for this run. Tokens stop working when the API restarts. " +
        "Run scripts/set-dev-secrets.ps1 once to store a key in user-secrets.");
}

if (app.Environment.IsDevelopment())
{
    // The documents and the interactive page exist in Development only. Hiding them is not security;
    // the endpoints themselves are exactly as reachable as before.
    app.MapOpenApi().AllowAnonymous();   // /openapi/v1.json and /openapi/v2.json (the fallback policy would otherwise ask for a token)

    // /swagger: the interactive page. It is only HTML and script (loaded from a CDN) and reads the two documents above from the same address,
    // so it is open (AllowAnonymous); every call it makes is still checked: use its Authorize button with a token from /api/v2/auth/token.
    app.MapGet("/swagger", () => Results.Content(SwaggerPage.Html, "text/html")).AllowAnonymous().ExcludeFromDescription();

    await app.PrepareAsync();
}

await app.RunAsync();

// No "public partial class Program;" any more: since .NET 10 the generated Program class is public, which is all that
// WebApplicationFactory<Program> in the integration tests needs (analyzer ASP0027).
