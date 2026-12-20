namespace ApexPost.Branch.Services;

/// <summary>The kinds of answer the API can give that are not a success. Each one gets its own message on screen.</summary>
public enum DataErrorKind
{
    /// <summary>400: ValidationProblemDetails with messages per field.</summary>
    Validation,

    /// <summary>401: wrong sign-in, or the session has ended.</summary>
    Unauthorized,

    /// <summary>403: the role is not allowed to do this.</summary>
    Forbidden,

    /// <summary>404: no shipment with that tracking number.</summary>
    NotFound,

    /// <summary>409: the ProblemDetails detail says why (duplicate tracking number, status change not allowed, ...).</summary>
    Conflict,

    /// <summary>429: the sign-in rate limit.</summary>
    TooManyRequests,

    /// <summary>The server could not be reached at all.</summary>
    Network,

    /// <summary>Anything else (500, an unreadable answer).</summary>
    Unexpected
}

/// <summary>
/// Thrown by every <see cref="IShipmentDataService"/> for an API answer that is not a success. ViewModels catch it and show
/// <see cref="UserMessage"/> and the field messages; the app never crashes on an API error.
/// </summary>
public sealed class DataServiceException : Exception
{
    private static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

    public DataServiceException(
        DataErrorKind kind,
        string? detail = null,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null,
        int? statusCode = null,
        Exception? innerException = null)
        : base(detail ?? kind.ToString(), innerException)
    {
        Kind = kind;
        Detail = detail;
        StatusCode = statusCode;
        FieldErrors = fieldErrors is null
            ? NoFieldErrors
            : new Dictionary<string, string[]>(fieldErrors, StringComparer.OrdinalIgnoreCase);
    }

    public DataErrorKind Kind { get; }

    /// <summary>The ProblemDetails detail from the API, when it sent one.</summary>
    public string? Detail { get; }

    public int? StatusCode { get; }

    /// <summary>Validation messages per API field name (TrackingNumber, WeightKg, RecipientName, ...).</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    /// <summary>The message for the user, as the assignment's error table asks.</summary>
    public string UserMessage => Kind switch
    {
        DataErrorKind.Validation => "Please correct the fields marked below.",
        DataErrorKind.Unauthorized => "Session expired. Please sign in again.",
        DataErrorKind.Forbidden => "You don't have permission to do this.",
        DataErrorKind.NotFound => "Shipment not found.",
        DataErrorKind.Conflict => string.IsNullOrWhiteSpace(Detail)
            ? "This change conflicts with the current state of the shipment."
            : Detail,
        DataErrorKind.TooManyRequests => "Too many attempts. Please wait a minute and try again.",
        DataErrorKind.Network => "Can't reach the server. Check the connection and try again.",
        _ => "Something went wrong. Please try again."
    };

    /// <summary>All messages for one field joined into one line, or null when the field is fine.</summary>
    public string? MessageFor(string field) =>
        FieldErrors.TryGetValue(field, out var messages) && messages.Length > 0 ? string.Join(" ", messages) : null;

    /// <summary>The messages whose key is not one of <paramref name="shownFields"/>, so a screen can still show them (banner).</summary>
    public IReadOnlyList<string> MessagesNotIn(IEnumerable<string> shownFields)
    {
        var shown = new HashSet<string>(shownFields, StringComparer.OrdinalIgnoreCase);
        return FieldErrors
            .Where(entry => !shown.Contains(entry.Key))
            .SelectMany(entry => entry.Value)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .ToList();
    }
}
