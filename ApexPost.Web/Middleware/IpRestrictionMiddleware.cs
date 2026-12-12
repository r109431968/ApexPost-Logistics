using System.Net;

namespace ApexPost.Web.Middleware;

public enum IpZone
{
    Admin = 1,
    Integration = 2
}

/// <summary>Endpoint metadata: marks an endpoint as reachable only from the allowlist of its zone.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class IpRestrictedAttribute(IpZone zone) : Attribute
{
    public IpZone Zone { get; } = zone;
}

/// <summary>
/// Allowlist from configuration, fail closed: an empty list or an unknown address is denied with 403.
///
/// Proxy risk: this reads Connection.RemoteIpAddress. Behind a reverse proxy or load balancer that is the
/// PROXY's address, so either everyone looks allowed or everyone looks blocked. The fix is
/// UseForwardedHeaders with KnownProxies/KnownNetworks set. It must never trust X-Forwarded-For from the
/// open internet, because any client can send that header and pretend to be an allowed address.
/// </summary>
public sealed class IpRestrictionMiddleware(
    RequestDelegate next, SecuritySettings settings, ILogger<IpRestrictionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var rule = context.GetEndpoint()?.Metadata.GetMetadata<IpRestrictedAttribute>();
        if (rule is null)
        {
            await next(context);
            return;
        }

        var allowed = rule.Zone == IpZone.Admin ? settings.AdminAllowedIps : settings.IntegrationAllowedIps;
        var remote = context.Connection.RemoteIpAddress;

        if (remote is null || !IsAllowed(remote, allowed))
        {
            logger.LogWarning(
                "Blocked {Zone} request from {RemoteIp} to {Path}",
                rule.Zone, remote?.ToString() ?? "unknown", LogSanitiser.Clean(context.Request.Path.Value));

            await ProblemWriter.WriteAsync(
                context, StatusCodes.Status403Forbidden, "Forbidden", "Your address is not allowed to use this endpoint.");
            return;
        }

        await next(context);
    }

    // Week 6 (A1, Sonar S3776): complexity 17 -> 1 + 4. One method per question: "which address is this?" and
    // "does this one entry allow it?".
    private static bool IsAllowed(IPAddress remote, string[] allowList)
    {
        var caller = AsIPv4WhenMapped(remote);
        return allowList.Any(entry => Allows(entry, caller));
    }

    /// <summary>::ffff:127.0.0.1 and 127.0.0.1 are the same caller.</summary>
    private static IPAddress AsIPv4WhenMapped(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    /// <summary>One allow-list entry: a network in CIDR form (10.0.0.0/8) or a single address. An empty entry allows nobody.</summary>
    private static bool Allows(string entry, IPAddress caller)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return false;

        var text = entry.Trim();
        if (text.Contains('/'))
            return IPNetwork.TryParse(text, out var network) && network.Contains(caller);

        return IPAddress.TryParse(text, out var address) && AsIPv4WhenMapped(address).Equals(caller);
    }
}
