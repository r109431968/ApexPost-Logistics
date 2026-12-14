using System.Text;
using System.Text.Json;

namespace ApexPost.Admin.Auth;

/// <summary>The claims of an API access token that the panel needs for its own screens.</summary>
public sealed record TokenClaims(string UserName, string Role, string? CourierId, DateTimeOffset? ExpiresAtUtc);

/// <summary>
/// Reads the payload of the JWT that the API returned, only to show who is signed in and when the session ends.
/// The signature is NOT checked here and does not need to be: the token came straight from the API over HTTPS, the panel never
/// trusts it for a decision, and the API checks the signature, issuer, audience and lifetime on every call.
/// </summary>
public static class AccessTokenReader
{
    public static TokenClaims? Read(string? accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            return null;

        var parts = accessToken.Split('.');
        if (parts.Length != 3)
            return null;

        try
        {
            using var payload = JsonDocument.Parse(Base64UrlDecode(parts[1]));
            var root = payload.RootElement;
            var userName = ReadString(root, "sub");
            var role = ReadString(root, "role");
            if (userName is null || role is null)
                return null;

            DateTimeOffset? expires = root.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var seconds)
                ? DateTimeOffset.FromUnixTimeSeconds(seconds)
                : null;

            return new TokenClaims(userName, role, ReadString(root, "courierId"), expires);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Base64UrlDecode(string part)
    {
        var base64 = part.Replace('-', '+').Replace('_', '/');
        base64 += (base64.Length % 4) switch
        {
            2 => "==",
            3 => "=",
            _ => ""
        };
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }
}
