namespace ApexPost.Admin.Services;

/// <summary>
/// An API failure in a form the pages can show: the HTTP status, the ProblemDetails title/detail, the trace id (the same id that
/// appears in the API logs and the trace view, so support can find the request) and the field errors of a ValidationProblemDetails.
/// Status 0 means the API could not be reached at all.
/// </summary>
public sealed record ApiError(int Status, string? Title, string? Detail, string? TraceId, IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();

    /// <summary>A short, plain heading for the alert, chosen by status code.</summary>
    public string Heading => Status switch
    {
        0 => "The API cannot be reached",
        400 => "Some values are not valid",
        401 => "Your session has expired",
        403 => "You are not allowed to do this",
        404 => "Not found",
        409 => "This conflicts with the current state",
        429 => "Too many attempts",
        >= 500 => "The API had a problem",
        _ => "The request failed"
    };

    /// <summary>The Bootstrap alert colour for this status.</summary>
    public string AlertCss => Status switch
    {
        400 or 409 or 429 => "alert-warning",
        404 => "alert-secondary",
        401 => "alert-info",
        _ => "alert-danger"
    };

    public static ApiError SessionExpired() =>
        new(401, "Session expired", "Your session has expired. Please sign in again.", null, NoFieldErrors);

    public static ApiError Unreachable(string detail) => new(0, null, detail, null, NoFieldErrors);
}

/// <summary>The outcome of one API call: either a value or an error, never both.</summary>
public sealed record ApiResult<T>(T? Value, ApiError? Error)
{
    public static ApiResult<T> Ok(T value) => new(value, null);

    public static ApiResult<T> Fail(ApiError error) => new(default, error);
}
