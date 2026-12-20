namespace ApexPost.Branch.Services;

/// <summary>
/// The one place that holds the ApexPost API address (multi-target platform abstraction).
/// <list type="bullet">
/// <item>Windows runs on the same PC as the API and trusts the ASP.NET Core development certificate, so it uses HTTPS.</item>
/// <item>The Android emulator reaches the PC through the special address 10.0.2.2 and does not trust that certificate, so it
/// uses the API's plain HTTP port. That is for Development only: the API is started with only its http URL (see README,
/// scripts\week7-8-start-api.ps1), and only a Debug build of the app allows clear-text traffic, and only to 10.0.2.2
/// (Platforms\Android\Resources\xml\network_security_config.xml, referenced from MainApplication in Debug).</item>
/// </list>
/// </summary>
public static class ApiEndpoint
{
#if ANDROID
    public const string BaseAddress = "http://10.0.2.2:5241/";
#else
    public const string BaseAddress = "https://localhost:7241/";
#endif

    /// <summary>How long one request may take before the app shows "Can't reach the server".</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
}
