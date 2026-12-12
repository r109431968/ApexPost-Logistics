using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Admin.Services;

/// <summary>
/// Turns the typed client's ApiException into an <see cref="ApiError"/>. The generated client already parses ProblemDetails and
/// ValidationProblemDetails for the status codes the OpenAPI document declares; anything else is read from the raw response text.
/// </summary>
public static class ApiErrorTranslator
{
    public static ApiError From(ApiException exception) => exception switch
    {
        ApiException<ValidationProblemDetails> validation => FromValidation(exception.StatusCode, validation.Result),
        ApiException<ProblemDetails> problem => new ApiError(
            exception.StatusCode, problem.Result.Title, problem.Result.Detail, TraceIdOf(problem.Result.AdditionalProperties), ApiError.NoFieldErrors),
        _ => FromResponseText(exception.StatusCode, exception.Response)
    };

    private static ApiError FromValidation(int status, ValidationProblemDetails problem)
    {
        var fields = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (problem.Errors is not null)
        {
            foreach (var (field, messages) in problem.Errors)
                fields[field] = messages?.ToArray() ?? [];
        }

        return new ApiError(status, problem.Title, problem.Detail, null, fields);
    }

    /// <summary>Reads title, detail, errors and traceId from a problem+json body; a body that is not JSON gives a bare status.</summary>
    public static ApiError FromResponseText(int status, string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
            return new ApiError(status, null, null, null, ApiError.NoFieldErrors);

        try
        {
            using var document = JsonDocument.Parse(response);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new ApiError(status, null, null, null, ApiError.NoFieldErrors);

            return new ApiError(status, ReadString(root, "title"), ReadString(root, "detail"), ReadString(root, "traceId"), ReadErrors(root));
        }
        catch (JsonException)
        {
            return new ApiError(status, null, null, null, ApiError.NoFieldErrors);
        }
    }

    private static Dictionary<string, string[]> ReadErrors(JsonElement root)
    {
        var fields = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Object)
            return fields;

        foreach (var field in errors.EnumerateObject())
        {
            fields[field.Name] = field.Value.ValueKind == JsonValueKind.Array
                ? field.Value.EnumerateArray().Where(m => m.ValueKind == JsonValueKind.String).Select(m => m.GetString() ?? "").ToArray()
                : [];
        }

        return fields;
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? TraceIdOf(IDictionary<string, object>? extensions) =>
        extensions is not null && extensions.TryGetValue("traceId", out var value) ? value?.ToString() : null;
}
