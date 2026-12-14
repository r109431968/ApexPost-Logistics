namespace ApexPost.Admin.Auth;

/// <summary>The role names in the API token (same values as ApiRoles in ApexPost.Api).</summary>
public static class AdminRoles
{
    public const string Admin = "Admin";
    public const string Courier = "Courier";
}

/// <summary>Why the user was sent back to the sign-in page. Shown there as a message.</summary>
public enum SignOutReason
{
    None,
    SignedOut,
    Expired
}
