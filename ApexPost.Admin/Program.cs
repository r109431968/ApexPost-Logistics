using ApexPost.Admin.Auth;
using ApexPost.Admin.Components;
using ApexPost.Admin.Services;
using ApexPost.Observability;
using Microsoft.AspNetCore.Components.Authorization;

// ApexPost Admin panel (Week 6, Part B): a Blazor front end whose ONLY backend is ApexPost.Api (see ADMIN-PANEL.md).
var builder = WebApplication.CreateBuilder(args);

// Same logging and telemetry conventions as the API: Serilog with masking, OpenTelemetry traces Admin -> API -> SQL.
builder.AddApexPostObservability("apexpost-admin");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// Who is signed in: one AdminSession per circuit, published to Blazor through the authentication state provider.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AdminSession>();
builder.Services.AddScoped<AdminAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(services => services.GetRequiredService<AdminAuthenticationStateProvider>());
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorizationCore();

// The API, through the Week 4 typed client. The base address is configuration (appsettings.json), not code.
var apiBaseUrl = builder.Configuration["ApexPostApi:BaseUrl"]
    ?? throw new InvalidOperationException("Set ApexPostApi:BaseUrl (the address of ApexPost.Api, ending with '/').");
builder.Services.AddHttpClient(AdminApi.HttpClientName, client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<AdminApi>();
builder.Services.AddScoped<FlashMessages>();

var app = builder.Build();

app.UseMiddleware<TraceCorrelationMiddleware>();
app.Use(async (context, next) =>
{
    // Browser protections. Blazor Server needs no inline script, no inline style and no eval, so nothing "unsafe-*" is allowed
    // (Sonar S7039). Styles come only from our own files (Bootstrap, app.css, the scoped-CSS bundle).
    var headers = context.Response.Headers;
    headers.ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    await next(context);
});
app.UseApexPostRequestLogging();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApp => errorApp.Run(context =>
    {
        context.Response.ContentType = "text/plain";
        return context.Response.WriteAsync("Something went wrong in the ApexPost Admin panel. Please reload the page.");
    }));
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found");
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync();
