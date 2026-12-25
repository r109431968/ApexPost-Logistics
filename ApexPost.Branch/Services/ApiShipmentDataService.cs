using ApexPost.Branch.Models;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 8: <see cref="IShipmentDataService"/> over the live ApexPost API, through the Week 4 typed client (ApexPost.Client).
/// <list type="bullet">
/// <item>Every call goes through <see cref="IApexPostClient"/>; no raw HTTP anywhere in the app.</item>
/// <item>The JWT from sign-in is attached to every call by <see cref="BearerTokenHandler"/>; it stays in memory only.</item>
/// <item>Every error becomes a <see cref="DataServiceException"/> (<see cref="ApiErrorMapper"/>), the same type the
/// in-memory service throws, so pages and ViewModels did not change when the app switched to the API.</item>
/// <item>The API's DTOs are mapped to the app's own models here and nowhere else.</item>
/// </list>
/// </summary>
public sealed class ApiShipmentDataService : IShipmentDataService
{
    /// <summary>The largest page the API allows; used when the app has to read every page.</summary>
    private const int LargestPageSize = 50;

    private readonly AppSession _session;
    private readonly AppSettings _settings;
    private HttpClient _httpClient;
    private IApexPostClient _client;
    private Uri _baseAddress;

    public ApiShipmentDataService(AppSession session, AppSettings settings)
    {
        _session = session;
        _settings = settings;
        _baseAddress = ApiEndpoint.Resolve(settings.ApiAddressOverride);
        (_httpClient, _client) = CreateClient(_baseAddress);
    }

    public string SourceDescription => $"ApexPost API · {_baseAddress}";

    public Task<UserSession> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        UseCurrentAddress();
        return CallAsync(async token =>
        {
            var response = await _client.CreateTokenV2Async(
                new TokenRequest { UserName = userName.Trim(), Password = password }, token);

            var claims = AccessTokenReader.Read(response.AccessToken)
                ?? throw new DataServiceException(DataErrorKind.Unexpected, "The API returned an access token the app cannot read.");

            return new UserSession
            {
                UserName = claims.UserName,
                Role = claims.Role,
                CourierId = claims.CourierId,
                AccessToken = response.AccessToken,
                ExpiresAtUtc = claims.ExpiresAtUtc ?? DateTimeOffset.UtcNow.AddSeconds(response.ExpiresInSeconds)
            };
        }, cancellationToken, requiresSession: false);
    }

    // One HttpClient for the whole life of the app (not one per call), as Microsoft recommends for client apps. It is replaced
    // only when the API address in Settings (or on the sign-in page) changed, and only at sign-in, when no other call runs.
    private (HttpClient Http, IApexPostClient Client) CreateClient(Uri baseAddress)
    {
        var httpClient = new HttpClient(new BearerTokenHandler(_session))
        {
            BaseAddress = baseAddress,
            Timeout = ApiEndpoint.RequestTimeout
        };
        return (httpClient, new ApexPostClient(httpClient));
    }

    private void UseCurrentAddress()
    {
        var address = ApiEndpoint.Resolve(_settings.ApiAddressOverride);
        if (address == _baseAddress)
            return;
        var old = _httpClient;
        _baseAddress = address;
        (_httpClient, _client) = CreateClient(address);
        old.Dispose();
    }

    public Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default) =>
        CallAsync(async token =>
        {
            var city = string.IsNullOrWhiteSpace(query.City) ? null : query.City.Trim();
            var page = await _client.ListShipmentsV2Async(query.Page, query.PageSize, ToApi(query.Status), city, token);

            return new ShipmentPage
            {
                Items = (page.Items ?? []).Select(ToModel).ToList(),
                Page = page.Page,
                PageSize = page.PageSize,
                TotalCount = page.TotalCount
            };
        }, cancellationToken);

    // The list answer carries the total, so one tiny page is enough to count.
    public Task<int> CountShipmentsAsync(ShipmentStatus? status = null, CancellationToken cancellationToken = default) =>
        CallAsync(async token =>
            (await _client.ListShipmentsV2Async(1, 1, ToApi(status), null, token)).TotalCount, cancellationToken);

    // API limitation: there is no "created on" filter, so the app reads every page (50 at a time) and counts the shipments
    // created today in the device's time zone. Documented in MAUI-DESIGN.md.
    public Task<int> CountCreatedTodayAsync(CancellationToken cancellationToken = default) =>
        CallAsync(async token =>
        {
            var today = DateTime.Now.Date;
            var count = 0;
            var pageNumber = 1;

            while (true)
            {
                var page = await _client.ListShipmentsV2Async(pageNumber, LargestPageSize, null, null, token);
                var items = page.Items ?? [];
                count += items.Count(shipment => shipment.CreatedAtUtc.ToLocalTime().Date == today);

                if (items.Count == 0 || pageNumber * LargestPageSize >= page.TotalCount)
                    return count;

                pageNumber++;
            }
        }, cancellationToken);

    public Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync(async token => ToModel(await _client.GetShipmentV2Async(trackingNumber.Trim(), token)), cancellationToken);

    public Task<IReadOnlyList<ShipmentScan>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<ShipmentScan>>(async token =>
        {
            var scans = await _client.ListScansV2Async(trackingNumber.Trim(), token);
            return (scans ?? []).Select(ToModel).OrderBy(scan => scan.ScannedAtUtc).ToList();
        }, cancellationToken);

    public Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default) =>
        CallAsync(async token => ToModel(await _client.CreateShipmentV2Async(new CreateShipmentRequest
        {
            TrackingNumber = draft.TrackingNumber.Trim(),
            WeightKg = draft.WeightKg,
            RecipientName = draft.RecipientName.Trim(),
            RecipientPhone = draft.RecipientPhone.Trim(),
            RecipientAddress = draft.RecipientAddress.Trim(),
            RecipientCity = draft.RecipientCity.Trim()
        }, token)), cancellationToken);

    public Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default) =>
        CallAsync(async token => ToModel(await _client.ReplaceShipmentV2Async(trackingNumber.Trim(), new UpdateShipmentRequest
        {
            WeightKg = draft.WeightKg,
            RecipientName = draft.RecipientName.Trim(),
            RecipientPhone = draft.RecipientPhone.Trim(),
            RecipientAddress = draft.RecipientAddress.Trim(),
            RecipientCity = draft.RecipientCity.Trim()
        }, token)), cancellationToken);

    public Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default) =>
        CallAsync(async token => ToModel(await _client.UpdateShipmentStatusV2Async(
            trackingNumber.Trim(), new UpdateStatusRequest { Status = ToApi(status) }, token)), cancellationToken);

    public Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync(async token =>
        {
            await _client.DeleteShipmentV2Async(trackingNumber.Trim(), token);
            return true;
        }, cancellationToken);

    /// <summary>
    /// Runs one API call. Before it: a session whose token has already expired is treated like a 401, so the app goes to the
    /// sign-in page without sending a request it knows will fail. After it: every error becomes a DataServiceException.
    /// </summary>
    private async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken, bool requiresSession = true)
    {
        if (requiresSession)
        {
            var current = _session.Current;
            if (current is null || current.IsExpired(DateTimeOffset.UtcNow))
                throw new DataServiceException(DataErrorKind.Unauthorized, "The session has expired.", statusCode: 401);
        }

        try
        {
            return await call(cancellationToken);
        }
        catch (ApiException exception)
        {
            throw ApiErrorMapper.FromApi(exception);
        }
        catch (Exception exception) when (ApiErrorMapper.IsNetworkFailure(exception, cancellationToken))
        {
            // Only the address and the error type go to the log: no token, no request body.
            ErrorLog.Write("API", exception, $"No answer from {_baseAddress}");
            throw new DataServiceException(DataErrorKind.Network, exception.Message, innerException: exception);
        }
    }

    private static ParcelStatus? ToApi(ShipmentStatus? status) => status is { } value ? ToApi(value) : null;

    private static ParcelStatus ToApi(ShipmentStatus status) => Enum.Parse<ParcelStatus>(status.ToString());

    private static ShipmentStatus ToModel(ParcelStatus status) => Enum.Parse<ShipmentStatus>(status.ToString());

    private static ScanType? ToModel(ParcelScanType? scanType) =>
        scanType is { } value ? Enum.Parse<ScanType>(value.ToString()) : null;

    private static Shipment ToModel(ShipmentResponseV2 response) => new()
    {
        TrackingNumber = response.TrackingNumber,
        WeightKg = response.WeightKg,
        RecipientName = response.Recipient?.Name ?? "",
        RecipientPhone = response.Recipient?.Phone ?? "",
        RecipientAddress = response.Recipient?.Address ?? "",
        RecipientCity = response.Recipient?.City ?? "",
        Status = ToModel(response.Status),
        CreatedAtUtc = response.CreatedAtUtc,
        UpdatedAtUtc = response.UpdatedAtUtc,
        LatestScan = response.LatestScan is { } scan && !string.IsNullOrWhiteSpace(scan.Location)
            ? new LatestScan { ScanType = ToModel(scan.ScanType), Location = scan.Location, ScannedAtUtc = scan.ScannedAtUtc }
            : null
    };

    private static ShipmentScan ToModel(ScanResponseV2 response) => new()
    {
        ScanId = response.ScanId,
        ScanType = ToModel(response.ScanType),
        CourierId = response.CourierId,
        Location = response.Location,
        ScannedAtUtc = response.ScannedAtUtc,
        Notes = response.Notes,
        RecipientSignatureName = response.RecipientSignatureName
    };
}
