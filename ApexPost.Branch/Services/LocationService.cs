using System.Diagnostics;

namespace ApexPost.Branch.Services;

/// <summary>One position with what decision D3 needs: accuracy and how long the fix took.</summary>
public sealed record GeoFix(
    double Latitude,
    double Longitude,
    double? AccuracyMetres,
    DateTimeOffset Timestamp,
    TimeSpan TimeToFix,
    bool FromLastKnown,
    bool HighAccuracy)
{
    public Location Position => new(Latitude, Longitude);

    public string Details =>
        $"{(AccuracyMetres is { } accuracy ? $"± {accuracy:0} m" : "accuracy unknown")} · " +
        $"{(FromLastKnown ? "last known location" : $"fix in {TimeToFix.TotalSeconds:0.0} s")} · " +
        $"{(HighAccuracy ? "High" : "Medium")} accuracy · {Timestamp.ToLocalTime():HH:mm:ss}{AgeText}";

    /// <summary>
    /// Android can hand back a position it already had instead of a new one; its timestamp tells. Shown when it is more
    /// than a minute old, so a stale position is never taken for a fresh one (decision D3).
    /// </summary>
    private string AgeText
    {
        get
        {
            var age = DateTimeOffset.Now - Timestamp;
            if (age < TimeSpan.FromMinutes(1))
                return "";
            return age < TimeSpan.FromHours(1)
                ? $" · position {(int)age.TotalMinutes} min old"
                : $" · position {(int)age.TotalHours} h old";
        }
    }
}

public enum LocationProblem
{
    None,
    PermissionDenied,
    PermissionDeniedPermanently,
    NotSupported,
    LocationOff,
    Timeout
}

public sealed record LocationResult(GeoFix? Fix, LocationProblem Problem, PermissionOutcome Permission);

/// <summary>
/// GPS for UC2 (counter intake) and UC6 (nearest branch). Accuracy (Medium or High), timeout and the last-known fallback come
/// from Settings (decision D3). The time to fix is measured with a Stopwatch and shown on screen, so the user can compare
/// Medium and High on their own device.
/// </summary>
public sealed class LocationService
{
    private readonly IGeolocation _geolocation;
    private readonly AppSettings _settings;

    public LocationService(IGeolocation geolocation, AppSettings settings)
    {
        _geolocation = geolocation;
        _settings = settings;
    }

    public async Task<LocationResult> GetFixAsync(CancellationToken cancellationToken = default)
    {
        var permission = await PermissionService.RequestAsync<Permissions.LocationWhenInUse>();
        switch (permission)
        {
            case PermissionOutcome.Denied:
                return new LocationResult(null, LocationProblem.PermissionDenied, permission);
            case PermissionOutcome.DeniedPermanently:
                return new LocationResult(null, LocationProblem.PermissionDeniedPermanently, permission);
            case PermissionOutcome.NotSupported:
                return new LocationResult(null, LocationProblem.NotSupported, permission);
        }

        var high = _settings.GpsHighAccuracy;
        var request = new GeolocationRequest(
            high ? GeolocationAccuracy.High : GeolocationAccuracy.Medium,
            TimeSpan.FromSeconds(_settings.GpsTimeoutSeconds));
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var location = await MainThread.InvokeOnMainThreadAsync(() => _geolocation.GetLocationAsync(request, cancellationToken));
            stopwatch.Stop();
            if (location is not null)
                return new LocationResult(ToFix(location, stopwatch.Elapsed, fromLastKnown: false, high), LocationProblem.None, permission);

            // No fix within the timeout.
            if (_settings.UseLastKnownLocation && await _geolocation.GetLastKnownLocationAsync() is { } lastKnown)
                return new LocationResult(ToFix(lastKnown, stopwatch.Elapsed, fromLastKnown: true, high), LocationProblem.None, permission);

            return new LocationResult(null, LocationProblem.Timeout, permission);
        }
        catch (FeatureNotEnabledException)
        {
            return new LocationResult(null, LocationProblem.LocationOff, permission);
        }
        catch (FeatureNotSupportedException)
        {
            return new LocationResult(null, LocationProblem.NotSupported, permission);
        }
        catch (PermissionException)
        {
            return new LocationResult(null, LocationProblem.PermissionDenied, PermissionOutcome.Denied);
        }
    }

    /// <summary>The message for a missing fix; <paramref name="alternative"/> says what the page does without it.</summary>
    public static string MessageFor(LocationProblem problem, string alternative = "The record can be saved without it.") => problem switch
    {
        LocationProblem.PermissionDenied =>
            PermissionService.MessageFor(PermissionOutcome.Denied, "your location", alternative),
        LocationProblem.PermissionDeniedPermanently =>
            PermissionService.MessageFor(PermissionOutcome.DeniedPermanently, "location access", alternative),
        LocationProblem.NotSupported =>
            $"Location is not available on this device. {alternative}",
        LocationProblem.LocationOff =>
            $"Location is turned off on this device. Turn it on in the quick settings and try again. {alternative}",
        LocationProblem.Timeout =>
            $"No GPS fix arrived in time. Move closer to a window or outdoors and try again. {alternative}",
        _ => ""
    };

    private static GeoFix ToFix(Location location, TimeSpan timeToFix, bool fromLastKnown, bool high) => new(
        location.Latitude,
        location.Longitude,
        location.Accuracy,
        location.Timestamp.ToLocalTime(),   // the device reports UTC; pages show the local clock
        timeToFix,
        fromLastKnown,
        high);
}
