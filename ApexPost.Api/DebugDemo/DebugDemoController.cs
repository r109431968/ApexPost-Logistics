using System.Text;
using Asp.Versioning;
using ApexPost.Api.Security;
using ApexPost.Application.Abstractions;
using ApexPost.Infrastructure.Persistence.Sql;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Api.DebugDemo;

/// <summary>
/// WEEK 6 DEBUGGING DEMO (branch week6-debug-demo, never merged; DEBUG-DEMO.md): two endpoints with a planted performance bug
/// (manifest export) and a planted memory leak (lookup snapshots), to be found with Visual Studio's Diagnostic Tools and a memory
/// dump. Admin only and hidden from the OpenAPI document.
/// </summary>
[ApiController]
[Authorize(Roles = ApiRoles.Admin)]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/demo")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DebugDemoController(ApexPostDbContext db, IParcelService parcels) : ControllerBase
{
    private const int SnapshotBytes = 32 * 1024;

    /// <summary>The manifest as CSV: every shipment once per day, as many days as needed for about <paramref name="lines"/> lines.</summary>
    /// <param name="lines">How many lines the export should have (100 to 20 000).</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("manifest.csv")]
    public async Task<IActionResult> Manifest([FromQuery] int lines = 4000, CancellationToken cancellationToken = default)
    {
        var shipments = await db.Parcels.AsNoTracking()
            .OrderBy(parcel => parcel.TrackingNumber)
            .Select(parcel => new { parcel.TrackingNumber, parcel.RecipientCity, parcel.Status })
            .ToListAsync(cancellationToken);
        var rows = shipments.Select(shipment => new ManifestCsv.Row(shipment.TrackingNumber, shipment.RecipientCity, shipment.Status.ToString())).ToList();

        var days = Math.Clamp(Math.Clamp(lines, 100, 20_000) / Math.Max(rows.Count, 1), 1, 3650);
        var csv = ManifestCsv.Build(rows, days, DateOnly.FromDateTime(DateTime.UtcNow));
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", "manifest.csv");
    }

    /// <summary>Looks a shipment up and keeps a snapshot of the answer.</summary>
    /// <param name="trackingNumber">For example APX-10000004.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("lookup/{trackingNumber:regex(^APX-\\d{{8}}$)}")]
    public async Task<IActionResult> Lookup(string trackingNumber, CancellationToken cancellationToken)
    {
        var shipment = await parcels.GetAsync(trackingNumber, cancellationToken);
        LookupSnapshots.Add(new LookupSnapshot(trackingNumber, DateTimeOffset.UtcNow, new byte[SnapshotBytes]));
        return Ok(new { shipment.TrackingNumber, Status = shipment.Status.ToString(), SnapshotsKept = LookupSnapshots.Count });
    }
}
