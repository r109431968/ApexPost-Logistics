using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

namespace ApexPost.Admin.Auth;

/// <summary>
/// Tells Blazor who is signed in (AuthorizeView, the layout's redirect to /login) and handles the token lifetime:
/// <list type="bullet">
/// <item>Sign-in stores the session in the circuit and, encrypted with ASP.NET Core Data Protection, in the tab's sessionStorage,
/// so F5 does not sign the user out. Script in the page only sees ciphertext; closing the tab forgets it.</item>
/// <item>A timer fires when the token expires: the session is cleared and every page shows the sign-in screen with
/// "Your session has expired", even if the user does nothing.</item>
/// <item>AdminApi calls <see cref="SignOutAsync"/> when the API answers 401, for example after a restart of the API with a new key.</item>
/// </list>
/// </summary>
public sealed class AdminAuthenticationStateProvider(
    AdminSession session,
    ProtectedSessionStorage storage,
    TimeProvider time,
    ILogger<AdminAuthenticationStateProvider> logger) : AuthenticationStateProvider, IDisposable
{
    private const string StorageKey = "apexpost.admin.session";

    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private bool _restoreAttempted;
    private ITimer? _expiryTimer;

    /// <summary>Why the last sign-out happened; the sign-in page shows a matching message.</summary>
    public SignOutReason LastSignOutReason { get; private set; }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_restoreAttempted)
        {
            _restoreAttempted = true;
            await TryRestoreAsync();
        }

        return session.IsActiveAt(time.GetUtcNow()) ? new AuthenticationState(session.ToPrincipal()) : Anonymous;
    }

    public async Task SignInAsync(StoredSession newSession)
    {
        session.Start(newSession);
        LastSignOutReason = SignOutReason.None;
        _restoreAttempted = true;
        ScheduleExpiry();
        logger.LogInformation("Admin panel sign-in: role {UserRole}, session ends at {ExpiresAtUtc:u}", newSession.Role, newSession.ExpiresAtUtc);

        await TryStorageAsync(() => storage.SetAsync(StorageKey, newSession).AsTask());
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(session.ToPrincipal())));
    }

    public async Task SignOutAsync(SignOutReason reason)
    {
        var wasActive = session.AccessToken is not null;
        session.Clear();
        LastSignOutReason = reason;
        CancelExpiryTimer();
        if (wasActive)
            logger.LogInformation("Admin panel sign-out: {SignOutReason}", reason);

        await TryStorageAsync(() => storage.DeleteAsync(StorageKey).AsTask());
        NotifyAuthenticationStateChanged(Task.FromResult(Anonymous));
    }

    public void Dispose() => CancelExpiryTimer();

    private async Task TryRestoreAsync()
    {
        var stored = await ReadStoredSessionAsync();
        if (stored is null)
            return;

        if (stored.ExpiresAtUtc <= time.GetUtcNow())
        {
            LastSignOutReason = SignOutReason.Expired;
            await TryStorageAsync(() => storage.DeleteAsync(StorageKey).AsTask());
            return;
        }

        session.Start(stored);
        ScheduleExpiry();
    }

    private async Task<StoredSession?> ReadStoredSessionAsync()
    {
        try
        {
            var result = await storage.GetAsync<StoredSession>(StorageKey);
            return result.Success ? result.Value : null;
        }
        catch (Exception exception) when (IsStorageFailure(exception))
        {
            logger.LogDebug(exception, "Browser session storage is not available");
            return null;
        }
    }

    private void ScheduleExpiry()
    {
        CancelExpiryTimer();
        var dueTime = session.ExpiresAtUtc - time.GetUtcNow();
        if (dueTime < TimeSpan.Zero)
            dueTime = TimeSpan.Zero;

        _expiryTimer = time.CreateTimer(_ => OnTokenExpired(), state: null, dueTime, Timeout.InfiniteTimeSpan);
    }

    private void OnTokenExpired()
    {
        // Runs on a timer thread. The encrypted copy in sessionStorage is not deleted here (that needs the circuit's JS connection);
        // it is expired anyway, so the next restore throws it away.
        session.Clear();
        LastSignOutReason = SignOutReason.Expired;
        logger.LogInformation("Admin panel session expired; the user is sent to the sign-in page");
        NotifyAuthenticationStateChanged(Task.FromResult(Anonymous));
    }

    private void CancelExpiryTimer()
    {
        _expiryTimer?.Dispose();
        _expiryTimer = null;
    }

    /// <summary>
    /// Browser storage is a convenience: if it fails (the circuit is closing, the Data Protection keys changed, the browser blocks
    /// storage), the user simply has to sign in again. It must never break the page.
    /// </summary>
    private async Task TryStorageAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (IsStorageFailure(exception))
        {
            logger.LogDebug(exception, "Browser session storage is not available");
        }
    }

    private static bool IsStorageFailure(Exception exception) =>
        exception is CryptographicException or InvalidOperationException or JSException or JSDisconnectedException or TaskCanceledException;
}
