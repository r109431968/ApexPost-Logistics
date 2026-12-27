using System.Text.RegularExpressions;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 7 stand-in for the ApexPost API: sample shipments and scans in memory, in the same shapes as the API. So that every
/// screen can be built before the live API is connected, it answers the way the API does (401, 403, 404, 409, 429 and
/// validation messages with the API's field names and texts). The app itself still adds no rules: in Week 8 the real API
/// gives these answers. Demo sign-in: admin, courier007 or courier008 with the password "demo".
/// </summary>
public sealed partial class InMemoryShipmentDataService : IShipmentDataService
{
    private const string DemoPassword = "demo";
    private const int SignInLimitPerMinute = 10;
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(15);

    private static readonly Dictionary<string, (string Role, string? CourierId)> Users = new(StringComparer.OrdinalIgnoreCase)
    {
        ["admin"] = ("Admin", null),
        ["courier007"] = ("Courier", "courier-007"),
        ["courier008"] = ("Courier", "courier-008")
    };

    private readonly AppSession _session;
    private readonly object _gate = new();
    private readonly List<Shipment> _shipments;
    private readonly Dictionary<string, List<ShipmentScan>> _scans;
    private readonly Queue<DateTimeOffset> _signInAttempts = new();

    public InMemoryShipmentDataService(AppSession session)
    {
        _session = session;
        (_shipments, _scans) = SampleData.Create(DateTimeOffset.UtcNow);
    }

    public string SourceDescription => "Sample data on this device (no API)";

    public async Task<UserSession> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        lock (_gate)
        {
            // The API allows 10 sign-in requests per minute, then answers 429.
            while (_signInAttempts.Count > 0 && now - _signInAttempts.Peek() > TimeSpan.FromMinutes(1))
                _signInAttempts.Dequeue();
            if (_signInAttempts.Count >= SignInLimitPerMinute)
                throw new DataServiceException(DataErrorKind.TooManyRequests, statusCode: 429);
            _signInAttempts.Enqueue(now);
        }

        if (!Users.TryGetValue(userName.Trim(), out var user) || password != DemoPassword)
            throw new DataServiceException(DataErrorKind.Unauthorized, "Wrong user name or password.", statusCode: 401);

        return new UserSession
        {
            UserName = userName.Trim().ToLowerInvariant(),
            Role = user.Role,
            CourierId = user.CourierId,
            AccessToken = "in-memory-session",
            ExpiresAtUtc = now + TokenLifetime
        };
    }

    public async Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireSession();
        ValidatePaging(query);

        lock (_gate)
        {
            var matches = Filter(query.Status, query.City).ToList();
            var items = matches.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
            return new ShipmentPage { Items = items, Page = query.Page, PageSize = query.PageSize, TotalCount = matches.Count };
        }
    }

    public async Task<int> CountShipmentsAsync(ShipmentStatus? status = null, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireSession();
        lock (_gate)
            return Filter(status, null).Count();
    }

    public async Task<int> CountCreatedTodayAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireSession();
        var today = DateTime.Now.Date;
        lock (_gate)
            return _shipments.Count(shipment => shipment.CreatedAtUtc.ToLocalTime().Date == today);
    }

    public async Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireSession();
        lock (_gate)
            return Find(trackingNumber);
    }

    public async Task<IReadOnlyList<ShipmentScan>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var user = RequireSession();
        lock (_gate)
        {
            var shipment = Find(trackingNumber);
            var scans = _scans.TryGetValue(shipment.TrackingNumber, out var list) ? list : [];

            // As the API (Week 6 IDOR fix): an admin sees every scan, a courier only their own.
            return scans
                .Where(scan => user.IsAdmin || string.Equals(scan.CourierId, user.CourierId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(scan => scan.ScannedAtUtc)
                .ToList();
        }
    }

    public async Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireAdmin(RequireSession());
        ThrowIfInvalid(Validate(draft, includeTrackingNumber: true));

        lock (_gate)
        {
            var trackingNumber = draft.TrackingNumber.Trim().ToUpperInvariant();
            if (_shipments.Exists(shipment => shipment.TrackingNumber == trackingNumber))
                throw Conflict($"A shipment with tracking number '{trackingNumber}' already exists.");

            var now = DateTimeOffset.UtcNow;
            var created = Build(trackingNumber, draft, ShipmentStatus.Created, now, now, latestScan: null);
            _shipments.Add(created);
            _shipments.Sort((left, right) => string.CompareOrdinal(left.TrackingNumber, right.TrackingNumber));
            return created;
        }
    }

    public async Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireAdmin(RequireSession());

        lock (_gate)
        {
            var current = Find(trackingNumber);
            if (current.Status is ShipmentStatus.Delivered or ShipmentStatus.Failed)
                throw Conflict($"Shipment '{trackingNumber}' is {current.Status} and can no longer be edited.");

            ThrowIfInvalid(Validate(draft, includeTrackingNumber: false));
            var updated = Build(current.TrackingNumber, draft, current.Status, current.CreatedAtUtc, DateTimeOffset.UtcNow, current.LatestScan);
            Replace(current, updated);
            return updated;
        }
    }

    public async Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireSession();

        lock (_gate)
        {
            var current = Find(trackingNumber);
            if (!IsAllowedByApi(current.Status, status))
                throw Conflict($"A shipment cannot move from {current.Status} to {status}.");

            var updated = new Shipment
            {
                TrackingNumber = current.TrackingNumber,
                WeightKg = current.WeightKg,
                RecipientName = current.RecipientName,
                RecipientPhone = current.RecipientPhone,
                RecipientAddress = current.RecipientAddress,
                RecipientCity = current.RecipientCity,
                Status = status,
                CreatedAtUtc = current.CreatedAtUtc,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                LatestScan = current.LatestScan
            };
            Replace(current, updated);
            return updated;
        }
    }

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        RequireAdmin(RequireSession());

        lock (_gate)
        {
            var current = Find(trackingNumber);
            if (current.Status != ShipmentStatus.Created)
                throw Conflict($"Only a shipment in status Created can be deleted, but '{trackingNumber}' is {current.Status}.");

            _shipments.Remove(current);
            _scans.Remove(current.TrackingNumber);
        }
    }

    // ------------------------------------------------------------------ the API's answers, imitated

    private UserSession RequireSession()
    {
        var user = _session.Current;
        if (user is null || user.IsExpired(DateTimeOffset.UtcNow))
            throw new DataServiceException(DataErrorKind.Unauthorized, statusCode: 401);
        return user;
    }

    private static void RequireAdmin(UserSession user)
    {
        if (!user.IsAdmin)
            throw new DataServiceException(DataErrorKind.Forbidden, statusCode: 403);
    }

    private static DataServiceException Conflict(string detail) => new(DataErrorKind.Conflict, detail, statusCode: 409);

    // The same transitions as ParcelTransitions in the API's domain; the real app gets this answer from the API (409).
    private static bool IsAllowedByApi(ShipmentStatus from, ShipmentStatus to) => from switch
    {
        ShipmentStatus.Created => to == ShipmentStatus.PickedUp,
        ShipmentStatus.PickedUp => to == ShipmentStatus.InTransit,
        ShipmentStatus.InTransit => to == ShipmentStatus.OutForDelivery,
        ShipmentStatus.OutForDelivery => to is ShipmentStatus.Delivered or ShipmentStatus.Failed,
        _ => false
    };

    private static void ValidatePaging(ShipmentQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (query.Page < 1)
            errors["Page"] = ["The page must be 1 or more."];
        if (query.PageSize is < 1 or > 50)
            errors["PageSize"] = ["The page size must be between 1 and 50."];
        ThrowIfInvalid(errors);
    }

    private static Dictionary<string, string[]> Validate(ShipmentDraft draft, bool includeTrackingNumber)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (includeTrackingNumber)
        {
            if (string.IsNullOrWhiteSpace(draft.TrackingNumber))
                errors[ShipmentFields.TrackingNumber] = ["The TrackingNumber field is required."];
            else if (!TrackingNumberPattern().IsMatch(draft.TrackingNumber.Trim().ToUpperInvariant()))
                errors[ShipmentFields.TrackingNumber] = ["The tracking number must look like APX-12345678 (APX- and 8 digits)."];
        }

        if (draft.WeightKg is < 0.1 or > 70)
            errors[ShipmentFields.WeightKg] = ["The weight must be between 0.1 and 70 kg."];

        RequireText(errors, ShipmentFields.RecipientName, draft.RecipientName, 100);

        if (string.IsNullOrWhiteSpace(draft.RecipientPhone))
            errors[ShipmentFields.RecipientPhone] = ["The RecipientPhone field is required."];
        else if (!PhonePattern().IsMatch(draft.RecipientPhone.Trim()))
            errors[ShipmentFields.RecipientPhone] = ["The phone number is not valid."];

        RequireText(errors, ShipmentFields.RecipientAddress, draft.RecipientAddress, 200);
        RequireText(errors, ShipmentFields.RecipientCity, draft.RecipientCity, 80);
        return errors;
    }

    private static void RequireText(Dictionary<string, string[]> errors, string field, string value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            errors[field] = [$"The {field} field is required."];
        else if (value.Trim().Length > maximumLength)
            errors[field] = [$"The field {field} must be a string with a maximum length of {maximumLength}."];
    }

    private static void ThrowIfInvalid(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
            throw new DataServiceException(DataErrorKind.Validation, "One or more validation errors occurred.", errors, 400);
    }

    [GeneratedRegex(@"^APX-\d{8}$")]
    private static partial Regex TrackingNumberPattern();

    [GeneratedRegex(@"^\+?[0-9][0-9 ()\-]{5,18}[0-9]$")]
    private static partial Regex PhonePattern();

    // ------------------------------------------------------------------ storage helpers

    private IEnumerable<Shipment> Filter(ShipmentStatus? status, string? city) =>
        _shipments.Where(shipment =>
            (status is null || shipment.Status == status)
            && (string.IsNullOrWhiteSpace(city) || string.Equals(shipment.RecipientCity, city.Trim(), StringComparison.OrdinalIgnoreCase)));

    private Shipment Find(string trackingNumber) =>
        _shipments.Find(shipment => string.Equals(shipment.TrackingNumber, trackingNumber.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? throw new DataServiceException(DataErrorKind.NotFound, $"Shipment '{trackingNumber}' was not found.", statusCode: 404);

    private void Replace(Shipment current, Shipment updated) => _shipments[_shipments.IndexOf(current)] = updated;

    private static Shipment Build(string trackingNumber, ShipmentDraft draft, ShipmentStatus status,
        DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc, LatestScan? latestScan) => new()
        {
            TrackingNumber = trackingNumber,
            WeightKg = Math.Round(draft.WeightKg, 2),
            RecipientName = draft.RecipientName.Trim(),
            RecipientPhone = draft.RecipientPhone.Trim(),
            RecipientAddress = draft.RecipientAddress.Trim(),
            RecipientCity = draft.RecipientCity.Trim(),
            Status = status,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
            LatestScan = latestScan
        };
}
