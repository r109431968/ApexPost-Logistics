using System.Net.Http.Headers;

namespace ApexPost.Branch.Services;

/// <summary>
/// Puts the JWT from sign-in on every request the typed client sends: "Authorization: Bearer &lt;token&gt;".
/// The token is read from <see cref="AppSession"/> at the moment of each request, so it is never copied anywhere else and
/// after sign-out (or a 401) the next request goes without it. The sign-in request itself has no session yet, so it goes
/// without a token, as the API expects.
/// </summary>
public sealed class BearerTokenHandler : DelegatingHandler
{
    private readonly AppSession _session;

    public BearerTokenHandler(AppSession session)
        : base(new HttpClientHandler())
    {
        _session = session;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = _session.Current?.AccessToken;
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return base.SendAsync(request, cancellationToken);
    }
}
