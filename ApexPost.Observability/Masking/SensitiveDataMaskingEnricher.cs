using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability.Masking;

/// <summary>
/// The last enricher of every logger: walks all properties of an event and masks secrets and personal data
/// (by property name, and tokens or "password = x" pairs inside any text). This catches what the destructuring policy cannot,
/// for example <c>logger.LogInformation("Header {Value}", authorizationHeader)</c> or a record logged without @.
/// </summary>
public sealed class SensitiveDataMaskingEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        List<LogEventProperty>? replacements = null;
        foreach (var (name, value) in logEvent.Properties)
        {
            var masked = SensitiveData.MaskValue(name, value);
            if (!ReferenceEquals(masked, value))
                (replacements ??= new List<LogEventProperty>()).Add(new LogEventProperty(name, masked));
        }

        if (replacements is null)
            return;

        foreach (var property in replacements)
            logEvent.AddOrUpdateProperty(property);
    }
}
