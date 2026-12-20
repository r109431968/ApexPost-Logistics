using System.Net.Sockets;
using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Turns what the typed client throws into a <see cref="DataServiceException"/>, so ViewModels only ever see one error type.
/// <list type="table">
/// <item><term>400</term><description>Validation: the ValidationProblemDetails "errors", keyed by field, shown next to the fields.</description></item>
/// <item><term>401</term><description>Unauthorized: the session ends, sign-in page with "Session expired".</description></item>
/// <item><term>403</term><description>Forbidden: "You don't have permission".</description></item>
/// <item><term>404</term><description>NotFound: "Shipment not found".</description></item>
/// <item><term>409</term><description>Conflict: the ProblemDetails "detail" written by the API.</description></item>
/// <item><term>429</term><description>TooManyRequests: "Too many attempts".</description></item>
/// <item><term>no answer</term><description>Network: "Can't reach the server", with a retry button.</description></item>
/// </list>
/// The messages themselves live in <see cref="DataServiceException.UserMessage"/>.
/// </summary>
public static class ApiErrorMapper
{
    public static DataServiceException FromApi(ApiException exception)
    {
        var (detail, fieldErrors) = exception switch
        {
            ApiException<ValidationProblemDetails> validation => (
                FirstText(validation.Result?.Detail, validation.Result?.Title),
                ToFieldErrors(validation.Result?.Errors)),
            ApiException<ProblemDetails> problem => (FirstText(problem.Result?.Detail, problem.Result?.Title), null),
            _ => ReadResponseText(exception.Response)
        };

        var kind = exception.StatusCode switch
        {
            400 or 422 => DataErrorKind.Validation,
            401 => DataErrorKind.Unauthorized,
            403 => DataErrorKind.Forbidden,
            404 => DataErrorKind.NotFound,
            409 => DataErrorKind.Conflict,
            429 => DataErrorKind.TooManyRequests,
            _ => DataErrorKind.Unexpected
        };

        if (kind == DataErrorKind.Unexpected)
            ErrorLog.Write("API", exception, $"Unexpected HTTP {exception.StatusCode}");

        return new DataServiceException(kind, detail, fieldErrors, exception.StatusCode, exception);
    }

    /// <summary>
    /// True when the request never got an HTTP answer: the API is not running, the address or port is wrong, the certificate is
    /// not trusted, the request timed out, or (Android) the platform handler reported a Java I/O error.
    /// A cancellation the app asked for is NOT a network failure.
    /// </summary>
    public static bool IsNetworkFailure(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        HttpRequestException => true,
        TaskCanceledException => !cancellationToken.IsCancellationRequested, // HttpClient.Timeout
        IOException => true,
        SocketException => true,
        _ => exception.GetType().FullName?.StartsWith("Java.", StringComparison.Ordinal) == true
    };

    // ASP.NET Core keys the errors by C# property name ("WeightKg"); a JSON error can come as "$.weightKg" and a nested
    // property as "Recipient.Name". All three become the app's field names (ShipmentFields), compared ignoring case.
    private static Dictionary<string, string[]>? ToFieldErrors(IDictionary<string, ICollection<string>>? errors)
    {
        if (errors is null || errors.Count == 0)
            return null;

        var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, messages) in errors)
        {
            var field = NormaliseField(key);
            var list = messages?.Where(message => !string.IsNullOrWhiteSpace(message)).ToArray() ?? [];
            result[field] = result.TryGetValue(field, out var existing) ? [.. existing, .. list] : list;
        }

        return result;
    }

    private static string NormaliseField(string key)
    {
        var field = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return field.Replace(".", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
    }

    // Used when the client could not read a typed body (for example an answer the contract does not list).
    private static (string? Detail, Dictionary<string, string[]>? FieldErrors) ReadResponseText(string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
            return (null, null);

        try
        {
            using var document = JsonDocument.Parse(response);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (null, null);

            Dictionary<string, string[]>? fieldErrors = null;
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                fieldErrors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var field in errors.EnumerateObject())
                {
                    fieldErrors[NormaliseField(field.Name)] = field.Value.ValueKind == JsonValueKind.Array
                        ? field.Value.EnumerateArray()
                            .Where(message => message.ValueKind == JsonValueKind.String)
                            .Select(message => message.GetString() ?? "")
                            .ToArray()
                        : [];
                }
            }

            return (FirstText(ReadString(root, "detail"), ReadString(root, "title")), fieldErrors);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? FirstText(params string?[] values) => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
}
