using System.Text;
using System.Text.Json;

namespace ApexPost.Admin.Tests;

/// <summary>Builds unsigned JWT-shaped strings with a chosen payload (the panel never checks signatures; the API does).</summary>
internal static class TestTokens
{
    public static string With(object payload)
    {
        static string Part(string json) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return Part("{\"alg\":\"HS256\",\"typ\":\"JWT\"}") + "." + Part(JsonSerializer.Serialize(payload)) + ".c2lnbmF0dXJl";
    }
}
