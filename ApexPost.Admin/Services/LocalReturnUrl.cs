namespace ApexPost.Admin.Services;

/// <summary>
/// Protects the sign-in page from an open redirect: after sign-in the user is only sent to a path of this panel,
/// never to an address that an attacker put into ?returnUrl= (for example //evil.example or https://evil.example).
/// </summary>
public static class LocalReturnUrl
{
    public const string Home = "/";

    public static string Sanitize(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl) || returnUrl[0] != '/')
            return Home;

        if (returnUrl.StartsWith("//", StringComparison.Ordinal)
            || returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            || returnUrl.Contains("://", StringComparison.Ordinal)
            || returnUrl.Any(char.IsControl))
            return Home;

        // Never back to the sign-in page itself.
        return returnUrl.StartsWith("/login", StringComparison.OrdinalIgnoreCase) ? Home : returnUrl;
    }

    /// <summary>The sign-in address that brings the user back to <paramref name="relativePath"/> afterwards.</summary>
    public static string LoginUrl(string relativePath, string? reason)
    {
        var returnUrl = Sanitize("/" + relativePath.TrimStart('/'));
        var url = "/login?returnUrl=" + Uri.EscapeDataString(returnUrl);
        return string.IsNullOrEmpty(reason) ? url : url + "&reason=" + Uri.EscapeDataString(reason);
    }
}
