using System.Diagnostics;
using System.Net.Http.Headers;
using ApexPost.Admin.Auth;
using ApexPost.Client;

namespace ApexPost.Admin.Services;

/// <summary>
/// The only way the panel talks to the outside world: every call goes through the Week 4 typed client (ApexPost.Client) to
/// ApexPost.Api. There is no database connection in this project.
///
/// For each call it: checks that the session is still valid (an expired session goes to the sign-in page instead of the API),
/// adds the Bearer token, starts a custom span, and turns every failure (ProblemDetails, ValidationProblemDetails, 401, 403, 404,
/// 409, 429, timeouts, API down) into an <see cref="ApiError"/> that the page shows. A 401 from the API signs the user out.
///
/// A new HttpClient (from IHttpClientFactory, so handlers are pooled) is taken per call and given the token of THIS circuit.
/// A DelegatingHandler cannot be used for that: handlers live in their own DI scope and cannot see the circuit's session.
/// </summary>
public sealed class AdminApi(
    IHttpClientFactory httpClientFactory,
    AdminSession session,
    AdminAuthenticationStateProvider authentication,
    TimeProvider time,
    ILogger<AdminApi> logger)
{
    public const string HttpClientName = "ApexPostApi";

    public Task<ApiResult<TokenResponse>> SignInAsync(string userName, string password, CancellationToken cancellationToken) =>
        CallAsync("SignIn", client => client.CreateTokenV2Async(new TokenRequest { UserName = userName, Password = password }, cancellationToken),
            cancellationToken, requiresSession: false);

    public Task<ApiResult<PagedResponseOfShipmentResponseV2>> ListShipmentsAsync(
        int page, int pageSize, ParcelStatus? status, string? city, CancellationToken cancellationToken) =>
        CallAsync("ListShipments", client => client.ListShipmentsV2Async(
            page, pageSize, status, string.IsNullOrWhiteSpace(city) ? null : city.Trim(), cancellationToken), cancellationToken);

    public Task<ApiResult<ShipmentResponseV2>> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken) =>
        CallAsync("GetShipment", client => client.GetShipmentV2Async(trackingNumber, cancellationToken), cancellationToken);

    public Task<ApiResult<ShipmentResponseV2>> CreateShipmentAsync(CreateShipmentRequest request, CancellationToken cancellationToken) =>
        CallAsync("CreateShipment", client => client.CreateShipmentV2Async(request, cancellationToken), cancellationToken);

    public Task<ApiResult<ShipmentResponseV2>> ReplaceShipmentAsync(
        string trackingNumber, UpdateShipmentRequest request, CancellationToken cancellationToken) =>
        CallAsync("ReplaceShipment", client => client.ReplaceShipmentV2Async(trackingNumber, request, cancellationToken), cancellationToken);

    public Task<ApiResult<ShipmentResponseV2>> ChangeStatusAsync(string trackingNumber, ParcelStatus status, CancellationToken cancellationToken) =>
        CallAsync("ChangeStatus", client => client.UpdateShipmentStatusV2Async(
            trackingNumber, new UpdateStatusRequest { Status = status }, cancellationToken), cancellationToken);

    public Task<ApiResult<bool>> DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken) =>
        CallAsync("DeleteShipment", async client =>
        {
            await client.DeleteShipmentV2Async(trackingNumber, cancellationToken);
            return true;
        }, cancellationToken);

    public Task<ApiResult<ICollection<ScanResponseV2>>> ListScansAsync(string trackingNumber, CancellationToken cancellationToken) =>
        CallAsync("ListScans", client => client.ListScansV2Async(trackingNumber, cancellationToken), cancellationToken);

    private async Task<ApiResult<T>> CallAsync<T>(
        string operation, Func<IApexPostClient, Task<T>> call, CancellationToken cancellationToken, bool requiresSession = true)
    {
        if (requiresSession && !session.IsActiveAt(time.GetUtcNow()))
        {
            await authentication.SignOutAsync(SignOutReason.Expired);
            return ApiResult<T>.Fail(ApiError.SessionExpired());
        }

        using var activity = AdminTelemetry.ActivitySource.StartActivity("ApexPost.Admin." + operation, ActivityKind.Internal);
        activity?.SetTag("apexpost.admin.operation", operation);

        try
        {
            var value = await call(CreateClient(requiresSession));
            return ApiResult<T>.Ok(value);
        }
        catch (ApiException exception)
        {
            var error = ApiErrorTranslator.From(exception);
            activity?.SetStatus(ActivityStatusCode.Error, error.Heading);
            activity?.SetTag("http.response.status_code", error.Status);
            logger.LogWarning("API call {Operation} failed with {StatusCode}: {ProblemTitle}", operation, error.Status, error.Title ?? error.Heading);

            if (error.Status == StatusCodes.Status401Unauthorized && requiresSession)
                await authentication.SignOutAsync(SignOutReason.Expired);

            return ApiResult<T>.Fail(error);
        }
        catch (HttpRequestException exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "API unreachable");
            logger.LogError(exception, "API call {Operation} could not reach the API", operation);
            return ApiResult<T>.Fail(ApiError.Unreachable("Check that ApexPost.Api is running (dotnet run --project ApexPost.Api --launch-profile https)."));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "Timeout");
            logger.LogWarning("API call {Operation} timed out", operation);
            return ApiResult<T>.Fail(ApiError.Unreachable("The API did not answer in time. Please try again."));
        }
    }

    private ApexPostClient CreateClient(bool withToken)
    {
        var http = httpClientFactory.CreateClient(HttpClientName);
        if (withToken && session.AccessToken is { } token)
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return new ApexPostClient(http);
    }
}
