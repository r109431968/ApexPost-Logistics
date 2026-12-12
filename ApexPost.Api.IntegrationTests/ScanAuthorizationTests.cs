using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApexPost.Api.IntegrationTests;

/// <summary>
/// Week 6 security fix (Burp, A3 - IDOR; see SECURITY-FINDINGS.md). Before the fix any courier could read every scan of any
/// shipment just by changing the tracking number in the URL, including other couriers' ids and recipients' signature names.
/// Now a courier only gets the scans they recorded; an admin still gets the whole history.
/// </summary>
public class ScanAuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string TrackingNumber = "APX-10000004";   // InTransit in the Development data, so new scans are accepted
    private const string Courier007ScanId = "scan::cccccccc-3333-4333-8333-cccccccccccc";

    private sealed record TokenBody(string AccessToken);

    private sealed record ScanBody(string ScanId, string CourierId);

    private async Task<HttpClient> SignedInAsync(string userName)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        var response = await client.PostAsJsonAsync("/api/v2/auth/token", new { userName, password = ApiFactory.DemoPassword });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    private async Task UploadScanAsCourier007Async()
    {
        using var courier007 = await SignedInAsync("courier007");
        var response = await courier007.PostAsJsonAsync($"/api/v2/shipments/{TrackingNumber}/scans", new
        {
            courierId = "courier-007",
            scans = new[]
            {
                new
                {
                    scanId = Courier007ScanId,
                    scanType = "InTransit",
                    location = "Northvale depot",
                    scannedAtUtc = new DateTimeOffset(2026, 11, 20, 8, 30, 0, TimeSpan.Zero)
                }
            }
        });
        response.EnsureSuccessStatusCode();
    }

    private async Task<List<ScanBody>> ScansSeenByAsync(string userName)
    {
        using var client = await SignedInAsync(userName);
        var response = await client.GetAsync($"/api/v2/shipments/{TrackingNumber}/scans");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<List<ScanBody>>() ?? [];
    }

    [Fact]
    public async Task AnotherCourier_DoesNotSeeTheScan()
    {
        // Arrange
        await UploadScanAsCourier007Async();

        // Act: courier008 asks for the same shipment's scans (the IDOR attempt).
        var seen = await ScansSeenByAsync("courier008");

        // Assert
        Assert.DoesNotContain(seen, scan => scan.ScanId == Courier007ScanId);
        Assert.All(seen, scan => Assert.Equal("courier-008", scan.CourierId));
    }

    [Fact]
    public async Task TheCourierWhoRecordedIt_SeesTheScan()
    {
        await UploadScanAsCourier007Async();

        var seen = await ScansSeenByAsync("courier007");

        Assert.Contains(seen, scan => scan.ScanId == Courier007ScanId);
        Assert.All(seen, scan => Assert.Equal("courier-007", scan.CourierId));
    }

    [Fact]
    public async Task Admin_SeesTheWholeHistory()
    {
        await UploadScanAsCourier007Async();

        var seen = await ScansSeenByAsync("admin");

        Assert.Contains(seen, scan => scan.ScanId == Courier007ScanId);
    }
}
