using ApexPost.Admin.Services;

namespace ApexPost.Admin.Tests;

/// <summary>The sign-in page must never send the user to another site (open redirect).</summary>
public class LocalReturnUrlTests
{
    [Theory]
    [InlineData("/shipments", "/shipments")]
    [InlineData("/shipments/APX-10000001?tab=scans", "/shipments/APX-10000001?tab=scans")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("shipments", "/")]
    [InlineData("//evil.example/steal", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example", "/")]
    [InlineData("/redirect?to=https://evil.example", "/")]
    [InlineData("/login?returnUrl=/shipments", "/")]
    [InlineData("/ship\nments", "/")]
    public void Sanitize_OnlyKeepsLocalPaths(string? returnUrl, string expected)
    {
        Assert.Equal(expected, LocalReturnUrl.Sanitize(returnUrl));
    }

    [Fact]
    public void LoginUrl_CarriesTheCurrentPageAndTheReason()
    {
        var url = LocalReturnUrl.LoginUrl("shipments/APX-10000001", "expired");

        Assert.Equal("/login?returnUrl=%2Fshipments%2FAPX-10000001&reason=expired", url);
    }
}
