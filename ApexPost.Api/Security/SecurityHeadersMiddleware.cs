namespace ApexPost.Api.Security;

/// <summary>
/// Week 6 security finding (Burp, A3; see SECURITY-FINDINGS.md): the API sent no browser protection headers except HSTS outside Development.
/// The API only returns JSON, so its policy allows nothing to load: no script, style, frame or plug-in can come from an API response,
/// and no other site can frame it. Responses are not cached either, because they carry per-user data and tokens.
/// OnStarting sets the headers on EVERY response, also on 401/403 challenges and on errors written by the exception handler.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    /// <summary>The policy for every API response.</summary>
    public const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    /// <summary>
    /// The policy for the /swagger page (Development only). That page is HTML that loads Swagger UI from jsDelivr (with Subresource
    /// Integrity hashes) and uses inline script, so it needs more than the API policy. It still cannot be framed and can only call
    /// this API (connect-src 'self').
    /// </summary>
    public const string SwaggerPagePolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; img-src 'self' data:; connect-src 'self'; " +
        "frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        var isSwaggerPage = environment.IsDevelopment()
            && context.Request.Path.Equals("/swagger", StringComparison.OrdinalIgnoreCase);

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = isSwaggerPage ? SwaggerPagePolicy : ApiPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            if (headers.CacheControl.Count == 0)
                headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });

        return next(context);
    }
}
