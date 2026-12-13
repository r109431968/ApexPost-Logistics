using ApexPost.Observability.Masking;
using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// Week 6 (A5): proof that tokens, passwords, API keys and recipient data never reach a log sink, whichever way a developer
/// logs them (a named property, an object with @, a record without @, a header text, a dictionary, the log context).
/// The logger here is built with exactly the masking pieces that ApexPost.Observability adds to every host.
/// </summary>
public class SensitiveDataMaskingTests
{
    private const string Jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJhZG1pbiJ9.c2lnbmF0dXJlLXZhbHVl";
    private const string Password = "Secret-Passw0rd-123!";
    private const string PartnerKey = "apx_4f1c9e7a2b";

    private sealed record TokenRequest(string UserName, string Password);

    private sealed record ShipmentLogView(string TrackingNumber, string RecipientName, string RecipientPhone, string RecipientAddress);

    private sealed record PartnerCall(string Route, string ApiKey, string AccessToken);

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    /// <summary>Logs through a masking logger and returns everything a sink would write (rendered message and all properties).</summary>
    private static string LogAndCapture(Action<Serilog.ILogger> write)
    {
        var sink = new CollectingSink();
        using (var logger = new LoggerConfiguration()
                   .MinimumLevel.Verbose()
                   .Enrich.FromLogContext()
                   .Destructure.With<SensitiveDataDestructuringPolicy>()
                   .Enrich.With<SensitiveDataMaskingEnricher>()
                   .WriteTo.Sink(sink)
                   .CreateLogger())
        {
            write(logger);
        }

        // The rendered message plus every property, the way a sink writes them.
        using var output = new StringWriter();
        foreach (var logEvent in sink.Events)
        {
            logEvent.RenderMessage(output);
            foreach (var (name, value) in logEvent.Properties)
            {
                output.Write(' ');
                output.Write(name);
                output.Write('=');
                value.Render(output);
            }

            output.WriteLine();
        }

        return output.ToString();
    }

    [Fact]
    public void PropertyWithASensitiveName_IsMasked()
    {
        var written = LogAndCapture(log => log.Information("Sign-in attempt by {UserName} with {Password}", "admin", Password));

        Assert.DoesNotContain(Password, written);
        Assert.DoesNotContain("\"admin\"", written);
        Assert.Contains(SensitiveData.Mask, written);
    }

    [Fact]
    public void ObjectLoggedWithAt_PersonalDataIsMasked_OtherFieldsAreKept()
    {
        var shipment = new ShipmentLogView("APX-10000001", "Asha Verma", "+44 7700 900123", "1 High Street, Brightport");

        var written = LogAndCapture(log => log.Information("Shipment changed {@Shipment}", shipment));

        Assert.Contains("APX-10000001", written);
        Assert.DoesNotContain("Asha", written);
        Assert.DoesNotContain("7700", written);
        Assert.DoesNotContain("High Street", written);
    }

    [Fact]
    public void ObjectLoggedWithAt_ApiKeyAndAccessTokenAreMasked()
    {
        var call = new PartnerCall("/api/v2/partner/shipments/APX-10000001", PartnerKey, Jwt);

        var written = LogAndCapture(log => log.Information("Partner call {@Call}", call));

        Assert.Contains("/api/v2/partner/shipments/APX-10000001", written);
        Assert.DoesNotContain(PartnerKey, written);
        Assert.DoesNotContain("eyJhbGci", written);
    }

    [Fact]
    public void TokenInsideAnyText_IsMasked()
    {
        var written = LogAndCapture(log => log.Information("Incoming header {Header}", "Bearer " + Jwt));

        Assert.DoesNotContain("eyJhbGci", written);
        Assert.Contains("Bearer ***", written);
    }

    [Fact]
    public void RecordLoggedWithoutAt_PasswordInItsTextIsMasked()
    {
        // Without @ Serilog writes the record's ToString(): "TokenRequest { UserName = admin, Password = ... }".
        var written = LogAndCapture(log => log.Information("Token request {Request}", new TokenRequest("admin", Password)));

        Assert.DoesNotContain(Password, written);
        Assert.Contains("Password = ***", written);
    }

    [Fact]
    public void HeaderDictionary_ApiKeyIsMasked_OtherHeadersAreKept()
    {
        var headers = new Dictionary<string, string> { ["X-Api-Key"] = PartnerKey, ["Accept"] = "application/json" };

        var written = LogAndCapture(log => log.Information("Request headers {@Headers}", headers));

        Assert.DoesNotContain(PartnerKey, written);
        Assert.Contains("application/json", written);
    }

    [Fact]
    public void LogContextProperty_IsMaskedToo()
    {
        var written = LogAndCapture(log =>
        {
            using (LogContext.PushProperty("AccessToken", Jwt))
                log.Information("Calling the API");
        });

        Assert.DoesNotContain("eyJhbGci", written);
    }

    [Theory]
    [InlineData("Password", true)]
    [InlineData("X-Api-Key", true)]
    [InlineData("api_key", true)]
    [InlineData("AccessToken", true)]
    [InlineData("Authorization", true)]
    [InlineData("ConnectionString", true)]
    [InlineData("RecipientName", true)]
    [InlineData("RecipientPhone", true)]
    [InlineData("RecipientAddress", true)]
    [InlineData("TrackingNumber", false)]
    [InlineData("RecipientCity", false)]
    [InlineData("CourierId", false)]
    [InlineData("CorrelationId", false)]
    [InlineData("StatusCode", false)]
    [InlineData("RequestPath", false)]
    public void SensitiveNames_AreRecognised(string name, bool expected)
    {
        Assert.Equal(expected, SensitiveData.IsSensitiveName(name));
    }

    [Theory]
    [InlineData("https://localhost:7241", "https://localhost:7241")]   // Kestrel: "Now listening on: {address}"
    [InlineData("http://localhost:5241", "http://localhost:5241")]
    [InlineData("21 Canal Street, Northvale", "***")]                 // a person's address stays hidden
    [InlineData("https://partner.test/hook?token=abc123", "***")]     // a URL with a query string could carry a secret
    [InlineData("https://user:pass@partner.test/", "***")]            // and one with user info certainly does
    public void A_property_named_address_is_masked_unless_it_is_a_plain_server_url(string value, string expected)
    {
        var masked = SensitiveData.MaskValue("address", new ScalarValue(value));

        Assert.Equal(expected, Assert.IsType<ScalarValue>(masked).Value);
    }

    [Fact]
    public void A_url_under_any_other_sensitive_name_is_still_masked()
    {
        var masked = SensitiveData.MaskValue("RecipientAddress", new ScalarValue("https://localhost:7241"));

        Assert.Equal(SensitiveData.Mask, Assert.IsType<ScalarValue>(masked).Value);
    }
}
