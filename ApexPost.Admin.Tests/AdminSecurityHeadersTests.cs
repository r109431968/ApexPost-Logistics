using ApexPost.Admin.Services;
using Microsoft.AspNetCore.Http;

namespace ApexPost.Admin.Tests;

/// <summary>
/// Week 6 security fix SEC-18 (SonarQube S7039): the Admin panel's Content Security Policy allowed inline styles. These tests keep
/// the strict policy and the other protection headers from going away.
/// </summary>
public class AdminSecurityHeadersTests
{
    [Fact]
    public void Apply_SetsEveryProtectionHeader()
    {
        // Arrange
        var context = new DefaultHttpContext();

        // Act
        AdminSecurityHeaders.Apply(context.Response.Headers);

        // Assert
        var headers = context.Response.Headers;
        Assert.Equal(AdminSecurityHeaders.ContentSecurityPolicy, headers.ContentSecurityPolicy.ToString());
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("DENY", headers.XFrameOptions.ToString());
        Assert.Equal("no-referrer", headers["Referrer-Policy"].ToString());
    }

    [Fact]
    public void ContentSecurityPolicy_AllowsNothingUnsafe_AndNoFraming()
    {
        // Arrange
        var policy = AdminSecurityHeaders.ContentSecurityPolicy;

        // Assert: no 'unsafe-inline' / 'unsafe-eval' (the S7039 finding), scripts and styles only from the panel itself.
        Assert.DoesNotContain("'unsafe-", policy, StringComparison.Ordinal);
        Assert.Contains("script-src 'self';", policy, StringComparison.Ordinal);
        Assert.Contains("style-src 'self';", policy, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", policy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", policy, StringComparison.Ordinal);
    }
}
