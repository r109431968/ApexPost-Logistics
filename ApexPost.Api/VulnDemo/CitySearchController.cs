using Asp.Versioning;
using ApexPost.Api.Security;
using ApexPost.Infrastructure.Persistence.Sql;
using ApexPost.Infrastructure.VulnDemo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.VulnDemo;

/// <summary>
/// WEEK 6 VULNERABILITY DEMO (branch week6-vuln-demo, never merged; VULN-DEMO.md): searches tracking numbers by recipient city.
/// Admin only and hidden from the OpenAPI document; it exists to be attacked with Burp and caught by the tools.
/// </summary>
[ApiController]
[Authorize(Roles = ApiRoles.Admin)]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/demo/tracking-numbers")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class CitySearchController(ApexPostDbContext db) : ControllerBase
{
    /// <summary>Tracking numbers of the shipments that go to <paramref name="city"/>.</summary>
    /// <param name="city">The recipient's city.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<string>>> ByCity([FromQuery] string city, CancellationToken cancellationToken) =>
        Ok(await new CitySearch(db).TrackingNumbersInCityAsync(city, cancellationToken));
}
