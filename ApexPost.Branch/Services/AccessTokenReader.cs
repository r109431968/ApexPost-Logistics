using System.Text;
using System.Text.Json;

namespace ApexPost.Branch.Services;

/// <summary>The claims of the API's access token that the app needs for its own screens.</summary>
public sealed record AccessTokenClaims(string UserName, string Role, string? CourierId, DateTimeOffset? ExpiresAtUtc);

/// <summary>
/// Reads the payload of the JWT that the API returned (sub, role, courierId, exp), only to show who is signed in and to know
/// when the session ends. The signature is NOT checked here and does not need to be: the token came straight from the API,
/// the app never trusts it for a security decision, and the API checks signature, issuer, audience and lifetime on every call.
/// </summary>
public static class AccessTokenReader
{
    public static AccessTokenClaims? Read(string? accessToken)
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

            return new AccessTokenClaims(userName, role, ReadString(root, "courierId"), expires);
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
            0 => "",
            _ => throw new FormatException("The token payload is not valid Base64url.")
        };
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }
}
