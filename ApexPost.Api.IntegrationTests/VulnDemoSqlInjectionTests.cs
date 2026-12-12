using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApexPost.Api.IntegrationTests;

/// <summary>
/// Branch week6-vuln-demo (never merged; VULN-DEMO.md): the SQL injection fix in <c>CitySearch</c> holds. The vulnerable version
/// could not even be built (EF1002 is an error here); this test keeps the parameterised version honest from now on.
/// </summary>
public class VulnDemoSqlInjectionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record TokenBody(string AccessToken);

    private async Task<HttpClient> SignedInAsAdminAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        var response = await client.PostAsJsonAsync("/api/v2/auth/token", new { userName = "admin", password = ApiFactory.DemoPassword });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    [Fact]
    public async Task A_real_city_finds_its_shipments()
    {
        using var admin = await SignedInAsAdminAsync();

        var trackingNumbers = await admin.GetFromJsonAsync<List<string>>("/api/v2/demo/tracking-numbers?city=Northvale");

        Assert.Contains("APX-10000004", trackingNumbers!);
    }

    [Theory]
    [InlineData("' OR 1=1--")]
    [InlineData("x' OR 'a'='a")]
    [InlineData("Northvale' UNION SELECT * FROM Parcels--")]
    public async Task Sql_inside_the_city_is_treated_as_a_name(string city)
    {
        using var admin = await SignedInAsAdminAsync();

        var trackingNumbers = await admin.GetFromJsonAsync<List<string>>("/api/v2/demo/tracking-numbers?city=" + Uri.EscapeDataString(city));

        Assert.Empty(trackingNumbers!);
    }
}
