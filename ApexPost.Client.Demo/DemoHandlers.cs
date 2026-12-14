using System.Net.Http.Headers;

namespace ApexPost.Client.Demo;

// Sonar S3903: types live in a named namespace, not in the global one next to the top-level statements.

/// <summary>Holds the current access token. A real app keeps it in secure storage (the MAUI app uses SecureStorage).</summary>
internal sealed class TokenHolder
{
    public string? Token { get; set; }
}

/// <summary>Adds the Bearer token to every request.</summary>
internal sealed class BearerHandler(TokenHolder holder) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (holder.Token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", holder.Token);
        return base.SendAsync(request, cancellationToken);
    }
}
