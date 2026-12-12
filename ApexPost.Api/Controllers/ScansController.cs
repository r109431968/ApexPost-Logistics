using Asp.Versioning;
using ApexPost.Api.Contracts;
using ApexPost.Api.Security;
using ApexPost.Api.Mapping;
using ApexPost.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Controllers;

/// <summary>Scan history and the bulk upload of scans recorded offline (version 1, deprecated).</summary>
[ApiController]
[Authorize(Roles = ApiRoles.CourierOrAdmin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ApiVersion("1.0", Deprecated = true)]
[Route("api/v{version:apiVersion}/shipments/{trackingNumber:regex(^APX-\\d{{8}}$)}/scans")]
[Consumes("application/json")]
[Produces("application/json")]
[Tags("Scans")]
public sealed class ScansController(IParcelService parcels) : ControllerBase
{
    /// <summary>Uploads a batch of scans from the courier's offline store. Safe to repeat: scans that are already stored are skipped.</summary>
    /// <param name="trackingNumber">For example APX-12345678.</param>
    /// <param name="request">The courier and the scans.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <returns>How many scans were accepted, skipped as duplicates and rejected (with reasons).</returns>
    [HttpPost(Name = "UploadScans")]
    [EndpointSummary("Upload offline scans")]
    [ProducesResponseType<ScanUploadResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ScanUploadResponse>> Upload(string trackingNumber, ScanUploadRequest request, CancellationToken cancellationToken)
    {
        // A courier may only upload scans under their own courierId (taken from the token). Admins may upload for anyone.
        if (!User.MayUploadFor(request.CourierId))
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "The courierId in the request is not the courier in your token.");
        }

        return Ok((await parcels.UploadScansAsync(trackingNumber, request.CourierId, request.ToScanInputs(), cancellationToken)).ToResponse());
    }

    /// <summary>Lists the scans of a shipment, oldest first.</summary>
    /// <param name="trackingNumber">For example APX-12345678.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <returns>The scan history.</returns>
    [HttpGet(Name = "ListScans")]
    [EndpointSummary("Get the scan history")]
    [ProducesResponseType<IReadOnlyList<ScanResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<ScanResponse>>> List(string trackingNumber, CancellationToken cancellationToken) =>
        // A courier sees only their own scans; an admin sees the whole history (Week 6, IDOR fix, see SECURITY-FINDINGS.md).
        Ok((await parcels.ScansAsync(trackingNumber, cancellationToken))
            .Where(scan => User.MayReadScansOf(scan.CourierId))
            .Select(scan => scan.ToResponse())
            .ToList());
}
