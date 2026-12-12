using System.Security.Claims;

namespace ApexPost.Api.Security;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// True when the caller may record scans for this courier: an Admin may act for anyone; a Courier only for the courierId in
    /// their own token. The check uses the token, never a value the caller sends.
    /// </summary>
    public static bool MayUploadFor(this ClaimsPrincipal user, string courierId)
    {
        if (user.IsInRole(ApiRoles.Admin))
            return true;

        return user.IsInRole(ApiRoles.Courier)
            && string.Equals(user.FindFirst(ApiClaims.CourierId)?.Value, courierId, StringComparison.Ordinal);
    }

    /// <summary>
    /// Week 6 (A3, IDOR found with Burp; see SECURITY-FINDINGS.md): may the caller read a scan recorded by this courier?
    /// An Admin reads every scan; a Courier only the scans they recorded themselves (their courierId from the token),
    /// so changing the tracking number in the URL no longer shows other couriers' scans and recipients' signature names.
    /// </summary>
    public static bool MayReadScansOf(this ClaimsPrincipal user, string courierId) => user.MayUploadFor(courierId);
}
