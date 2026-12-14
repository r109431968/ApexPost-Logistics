using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ApexPost.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApexPost.Api.IntegrationTests;

/// <summary>
/// Week 6 security fix (Burp, A3; see SECURITY-FINDINGS.md): the API sends browser protection headers on EVERY response,
/// also on 401, 404 and error responses. Before the fix the API sent none of them; these tests keep the fix from going away.
/// </summary>
public class SecurityHeadersTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record TokenBody(string AccessToken);

    private static HttpClient NewClient(WebApplicationFactory<Program> app, string baseAddress = "https://localhost") =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(baseAddress),   // https, so the HTTPS redirect does not answer first
            AllowAutoRedirect = false
        });

    private async Task<HttpClient> SignedInAsync(string userName)
    {
        var client = NewClient(factory);
        var response = await client.PostAsJsonAsync("/api/v2/auth/token", new { userName, password = ApiFactory.DemoPassword });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    private static string? Header(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values))
            return string.Join(", ", values);
        return response.Content.Headers.TryGetValues(name, out var contentValues) ? string.Join(", ", contentValues) : null;
    }

    private static void AssertApiProtectionHeaders(HttpResponseMessage response)
    {
        Assert.Equal(SecurityHeadersMiddleware.ApiPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("no-store", Header(response, "Cache-Control"));
    }

    [Fact]
    public async Task Unauthenticated401_HasProtectionHeaders()
    {
        // Arrange
        using var client = NewClient(factory);

        // Act
        var response = await client.GetAsync("/api/v2/shipments/APX-10000001");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertApiProtectionHeaders(response);
    }

    [Fact]
    public async Task SignedIn200_HasProtectionHeaders()
    {
        // Arrange
        using var client = await SignedInAsync("admin");

        // Act
        var response = await client.GetAsync("/api/v2/shipments/APX-10000001");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertApiProtectionHeaders(response);
    }

    [Fact]
    public async Task TokenResponse_IsNotCached()
    {
        // Arrange
        using var client = NewClient(factory);

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/auth/token", new { userName = "admin", password = ApiFactory.DemoPassword });

        // Assert: a response that carries a token must never be stored by a browser or a proxy (RFC 6749, section 5.1).
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", Header(response, "Cache-Control"));
    }

    [Fact]
    public async Task UnknownRoute404_HasProtectionHeaders()
    {
        // Arrange
        using var client = await SignedInAsync("admin");

        // Act
        var response = await client.GetAsync("/api/v2/this-route-does-not-exist");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertApiProtectionHeaders(response);
    }

    [Fact]
    public async Task SwaggerPage_InDevelopment_GetsItsOwnPolicy()
    {
        // Arrange
        using var client = NewClient(factory);

        // Act
        var response = await client.GetAsync("/swagger");

        // Assert: the page may load Swagger UI from jsDelivr, but it still cannot be framed.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(SecurityHeadersMiddleware.SwaggerPagePolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
    }

    [Fact]
    public async Task SwaggerPage_LoadsCdnFilesOnlyWithIntegrityHashes()
    {
        // Arrange
        using var client = NewClient(factory);

        // Act
        var html = await client.GetStringAsync("/swagger");

        // Assert (SEC-16, SonarQube Web:S5725): every file the page loads from another site carries a Subresource Integrity hash,
        // so the browser refuses a changed CDN file instead of running it in the page.
        var externalTags = html.Split('<')
            .Where(tag => (tag.StartsWith("script", StringComparison.Ordinal) || tag.StartsWith("link", StringComparison.Ordinal))
                && tag.Contains("https://", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(2, externalTags.Count);
        Assert.All(externalTags, tag =>
        {
            Assert.Contains("integrity=\"sha384-", tag, StringComparison.Ordinal);
            Assert.Contains("crossorigin=\"anonymous\"", tag, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task OutsideDevelopment_HstsIsSent()
    {
        // Arrange: HSTS is only sent outside Development, and never for "localhost" (ASP.NET Core excludes it), so another host name is used.
        // Outside Development the API refuses to start without a signing key. Program.cs reads it while it builds the host, so it is
        // given as a host setting (UseSetting); ConfigureAppConfiguration values arrive too late for that. A fictional test-only key.
        using var production = factory.WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("Auth:Jwt:SigningKey", "test-only-hsts-signing-key-0123456789-abcdef"));
        using var client = NewClient(production, "https://apexpost.test");

        // Act
        var response = await client.GetAsync("/api/v2/shipments/APX-10000001");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("max-age=31536000; includeSubDomains", Header(response, "Strict-Transport-Security"));
        AssertApiProtectionHeaders(response);
    }
}
