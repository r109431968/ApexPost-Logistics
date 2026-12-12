using System.Security.Claims;

namespace ApexPost.Admin.Auth;

/// <summary>What is kept between page reloads of one browser tab (encrypted, see AdminAuthenticationStateProvider).</summary>
public sealed record StoredSession(string AccessToken, string UserName, string Role, string? CourierId, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// The signed-in user of ONE Blazor circuit (scoped service). The access token stays on the server: it is never written into the
/// page, so script in the browser cannot read it. It is only sent to the API in the Authorization header.
/// </summary>
public sealed class AdminSession
{
    /// <summary>A token is treated as expired a little early, so a call never leaves with a token that dies on the way.</summary>
    public static readonly TimeSpan ExpirySafetyMargin = TimeSpan.FromSeconds(15);

    public string? AccessToken { get; private set; }
    public string? UserName { get; private set; }
    public string? Role { get; private set; }
    public string? CourierId { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public bool IsAdmin => string.Equals(Role, AdminRoles.Admin, StringComparison.Ordinal);

    public bool IsActiveAt(DateTimeOffset now) => AccessToken is not null && now < ExpiresAtUtc;

    /// <summary>Builds a session from a new token. Returns null when the token cannot be read.</summary>
    public static StoredSession? FromToken(string accessToken, int expiresInSeconds, DateTimeOffset now)
    {
        var claims = AccessTokenReader.Read(accessToken);
        if (claims is null)
            return null;

        var expires = now.AddSeconds(expiresInSeconds) - ExpirySafetyMargin;
        if (claims.ExpiresAtUtc is { } tokenExpiry && tokenExpiry - ExpirySafetyMargin < expires)
            expires = tokenExpiry - ExpirySafetyMargin;

        return new StoredSession(accessToken, claims.UserName, claims.Role, claims.CourierId, expires);
    }

    public void Start(StoredSession session)
    {
        AccessToken = session.AccessToken;
        UserName = session.UserName;
        Role = session.Role;
        CourierId = session.CourierId;
        ExpiresAtUtc = session.ExpiresAtUtc;
    }

    public StoredSession? ToStored() =>
        AccessToken is null || UserName is null || Role is null
            ? null
            : new StoredSession(AccessToken, UserName, Role, CourierId, ExpiresAtUtc);

    public void Clear()
    {
        AccessToken = null;
        UserName = null;
        Role = null;
        CourierId = null;
        ExpiresAtUtc = default;
    }

    /// <summary>The user for AuthorizeView: name and role only, never the token.</summary>
    public ClaimsPrincipal ToPrincipal()
    {
        var claims = new List<Claim>();
        if (UserName is not null)
            claims.Add(new Claim(ClaimTypes.Name, UserName));
        if (Role is not null)
            claims.Add(new Claim(ClaimTypes.Role, Role));
        if (CourierId is not null)
            claims.Add(new Claim("courierId", CourierId));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "ApexPostApiToken", ClaimTypes.Name, ClaimTypes.Role));
    }
}
