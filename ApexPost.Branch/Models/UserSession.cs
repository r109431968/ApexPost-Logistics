namespace ApexPost.Branch.Models;

/// <summary>
/// The signed-in user. The JWT lives only here, in memory, for the session (the assignment keeps secure storage out of scope).
/// </summary>
public sealed class UserSession
{
    public required string UserName { get; init; }
    public required string Role { get; init; }
    public required string AccessToken { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }

    /// <summary>The courier id from the token (for example courier-007), or null for an admin.</summary>
    public string? CourierId { get; init; }

    public bool IsAdmin => string.Equals(Role, "Admin", StringComparison.OrdinalIgnoreCase);

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc >= ExpiresAtUtc;
}
