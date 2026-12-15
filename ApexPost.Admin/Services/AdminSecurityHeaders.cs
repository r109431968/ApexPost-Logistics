namespace ApexPost.Admin.Services;

/// <summary>
/// Browser protection headers of the Admin panel (Week 6, SEC-18 in SECURITY-FINDINGS.md). Blazor Server needs no inline script,
/// no inline style and no eval, so nothing "unsafe-*" is allowed (SonarQube S7039 flagged the first policy, which allowed inline
/// styles). Styles come only from our own files (Bootstrap, app.css, the scoped-CSS bundle). Tested in AdminSecurityHeadersTests.
/// </summary>
public static class AdminSecurityHeaders
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static void Apply(IHeaderDictionary headers)
    {
        ArgumentNullException.ThrowIfNull(headers);
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
    }
}
