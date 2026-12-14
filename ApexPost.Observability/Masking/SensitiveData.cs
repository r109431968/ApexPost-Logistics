using System.Text.RegularExpressions;
using Serilog.Events;

namespace ApexPost.Observability.Masking;

/// <summary>
/// What must never appear in a log: secrets (passwords, tokens, API keys, signing keys, connection strings, cookies)
/// and personal data of recipients (name, phone, address, e-mail). Used by the destructuring policy (objects) and by the
/// masking enricher (every property of every event). See OBSERVABILITY.md, "What is never logged".
/// </summary>
public static partial class SensitiveData
{
    /// <summary>The text written instead of a sensitive value.</summary>
    public const string Mask = "***";

    // Compared with the property name in lower case, without '-' and '_' (so X-Api-Key, api_key and ApiKey all match).
    private static readonly string[] SensitiveNameParts =
    [
        "password", "passwd", "secret", "token", "apikey", "authorization", "signingkey", "connectionstring", "cookie",
        "recipientname", "sendername", "username", "fullname", "phone", "email", "address"
    ];

    /// <summary>A JSON Web Token anywhere in a text (three base64url parts, the first one always starts with eyJ).</summary>
    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]*", RegexOptions.CultureInvariant)]
    private static partial Regex JwtPattern();

    /// <summary>"Bearer abc..." in a text, for example a copied Authorization header.</summary>
    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9._~+/=-]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex BearerPattern();

    /// <summary>"Password = x" / "apiKey: x" inside a text, for example a record's ToString() that was logged without @.</summary>
    [GeneratedRegex(@"(?<name>password|secret|token|api[-_]?key|signing[-_]?key)(?<sep>\s*[=:]\s*)[^,;}\s]+",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NamedSecretPattern();

    /// <summary>True when a property with this name holds a secret or personal data.</summary>
    public static bool IsSensitiveName(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        var normalised = name.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).ToLowerInvariant();
        foreach (var part in SensitiveNameParts)
        {
            if (normalised.Contains(part, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>Replaces tokens and "name = secret" pairs inside free text. Returns the same instance when nothing was found.</summary>
    public static string MaskText(string text)
    {
        if (text.Length == 0)
            return text;

        var masked = JwtPattern().Replace(text, Mask);
        masked = BearerPattern().Replace(masked, "Bearer " + Mask);
        masked = NamedSecretPattern().Replace(masked, match => match.Groups["name"].Value + match.Groups["sep"].Value + Mask);
        return string.Equals(masked, text, StringComparison.Ordinal) ? text : masked;
    }

    /// <summary>
    /// Masks a Serilog property value: the whole value when the name is sensitive, otherwise every nested value
    /// (objects, lists, dictionaries) and every text. Returns the same instance when nothing had to change.
    /// </summary>
    public static LogEventPropertyValue MaskValue(string? name, LogEventPropertyValue value)
    {
        if (IsSensitiveName(name))
            return IsServerUrl(name, value) ? value : new ScalarValue(Mask);

        return value switch
        {
            ScalarValue { Value: string text } => MaskScalarText(value, text),
            StructureValue structure => MaskStructure(structure),
            SequenceValue sequence => MaskSequence(sequence),
            DictionaryValue dictionary => MaskDictionary(dictionary),
            _ => value
        };
    }

    /// <summary>
    /// Kestrel logs "Now listening on: {address}" - a URL of this server, not a person's address. Only that exact name with a
    /// plain http(s) URL (no user info, no query string) is let through; "21 Canal Street" under the same name is still masked.
    /// </summary>
    private static bool IsServerUrl(string? name, LogEventPropertyValue value) =>
        string.Equals(name, "address", StringComparison.OrdinalIgnoreCase)
        && value is ScalarValue { Value: string text }
        && Uri.TryCreate(text, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.UserInfo.Length == 0
        && uri.Query.Length == 0;

    private static LogEventPropertyValue MaskScalarText(LogEventPropertyValue original, string text)
    {
        var masked = MaskText(text);
        return ReferenceEquals(masked, text) ? original : new ScalarValue(masked);
    }

    private static StructureValue MaskStructure(StructureValue structure)
    {
        var changed = false;
        var properties = new List<LogEventProperty>(structure.Properties.Count);
        foreach (var property in structure.Properties)
        {
            var masked = MaskValue(property.Name, property.Value);
            changed |= !ReferenceEquals(masked, property.Value);
            properties.Add(ReferenceEquals(masked, property.Value) ? property : new LogEventProperty(property.Name, masked));
        }

        return changed ? new StructureValue(properties, structure.TypeTag) : structure;
    }

    private static SequenceValue MaskSequence(SequenceValue sequence)
    {
        var changed = false;
        var elements = new List<LogEventPropertyValue>(sequence.Elements.Count);
        foreach (var element in sequence.Elements)
        {
            var masked = MaskValue(null, element);
            changed |= !ReferenceEquals(masked, element);
            elements.Add(masked);
        }

        return changed ? new SequenceValue(elements) : sequence;
    }

    private static DictionaryValue MaskDictionary(DictionaryValue dictionary)
    {
        var changed = false;
        var entries = new List<KeyValuePair<ScalarValue, LogEventPropertyValue>>(dictionary.Elements.Count);
        foreach (var entry in dictionary.Elements)
        {
            var masked = MaskValue(entry.Key.Value?.ToString(), entry.Value);
            changed |= !ReferenceEquals(masked, entry.Value);
            entries.Add(new KeyValuePair<ScalarValue, LogEventPropertyValue>(entry.Key, masked));
        }

        return changed ? new DictionaryValue(entries) : dictionary;
    }
}
