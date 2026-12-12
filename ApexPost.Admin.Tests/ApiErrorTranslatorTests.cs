using ApexPost.Admin.Services;
using ApexPost.Client;

namespace ApexPost.Admin.Tests;

/// <summary>Every API failure becomes something the page can show clearly (B3).</summary>
public class ApiErrorTranslatorTests
{
    private static readonly IReadOnlyDictionary<string, IEnumerable<string>> NoHeaders = new Dictionary<string, IEnumerable<string>>();
    private static readonly string[] PhoneError = ["The phone number is not valid."];

    [Fact]
    public void ValidationProblem_KeepsEveryFieldError()
    {
        var problem = new ValidationProblemDetails
        {
            Title = "One or more validation errors occurred.",
            Status = 400,
            Errors = new Dictionary<string, ICollection<string>>
            {
                ["RecipientPhone"] = ["The phone number is not valid."],
                ["WeightKg"] = ["The weight must be between 0.1 and 70 kg."]
            }
        };
        var exception = new ApiException<ValidationProblemDetails>("Bad Request", 400, "{}", NoHeaders, problem, null);

        var error = ApiErrorTranslator.From(exception);

        Assert.Equal(400, error.Status);
        Assert.Equal("Some values are not valid", error.Heading);
        Assert.Equal(PhoneError, error.FieldErrors["recipientPhone"]);
        Assert.Equal(2, error.FieldErrors.Count);
    }

    [Theory]
    [InlineData(401, "Your session has expired")]
    [InlineData(403, "You are not allowed to do this")]
    [InlineData(404, "Not found")]
    [InlineData(409, "This conflicts with the current state")]
    public void Problem_KeepsTitleAndDetail_AndGetsAHeadingForItsStatus(int status, string heading)
    {
        var problem = new ProblemDetails { Title = "The request conflicts with the current state", Detail = "Shipment 'APX-10000001' is Delivered.", Status = status };
        var exception = new ApiException<ProblemDetails>("Failed", status, "{}", NoHeaders, problem, null);

        var error = ApiErrorTranslator.From(exception);

        Assert.Equal(status, error.Status);
        Assert.Equal(heading, error.Heading);
        Assert.Equal("Shipment 'APX-10000001' is Delivered.", error.Detail);
    }

    [Fact]
    public void UndeclaredStatus_IsReadFromTheProblemJsonText()
    {
        const string body = """{"title":"Too Many Requests","status":429,"detail":"Try again in a minute.","traceId":"00-abc-def-01"}""";
        var exception = new ApiException("Unexpected", 429, body, NoHeaders, null);

        var error = ApiErrorTranslator.From(exception);

        Assert.Equal(429, error.Status);
        Assert.Equal("Too many attempts", error.Heading);
        Assert.Equal("Try again in a minute.", error.Detail);
        Assert.Equal("00-abc-def-01", error.TraceId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<html>Bad gateway</html>")]
    public void ResponseThatIsNotProblemJson_StillGivesTheStatus(string? body)
    {
        var error = ApiErrorTranslator.FromResponseText(502, body);

        Assert.Equal(502, error.Status);
        Assert.Equal("The API had a problem", error.Heading);
    }
}
