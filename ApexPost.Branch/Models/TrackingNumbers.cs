using System.Text.RegularExpressions;

namespace ApexPost.Branch.Models;

/// <summary>
/// The ApexPost tracking number rule, the same as the API's (APX- followed by 8 digits). Used by the scanner, the dispatch
/// bag, the CSV import and TrackingNumberBehavior, so the device rejects obvious mistakes before calling the API.
/// </summary>
public static partial class TrackingNumbers
{
    public const string Example = "APX-12345678";

    public const string FormatMessage = "The tracking number must look like APX-12345678 (APX- and 8 digits).";

    /// <summary>Trims and upper-cases what was scanned or typed.</summary>
    public static string Normalise(string? value) => (value ?? "").Trim().ToUpperInvariant();

    public static bool IsValid(string? value) => value is not null && Pattern().IsMatch(value);

    /// <summary>True while typing is still on the way to a valid number ("A", "APX-", "APX-1234"), used by the Entry behavior.</summary>
    public static bool IsValidPrefix(string? value) => value is not null && PrefixPattern().IsMatch(value);

    [GeneratedRegex(@"^APX-\d{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    [GeneratedRegex(@"^(A|AP|APX|APX-\d{0,8})?$", RegexOptions.CultureInvariant)]
    private static partial Regex PrefixPattern();
}

/// <summary>The API's other field rules, mirrored for the CSV preview (the API still checks everything again).</summary>
public static partial class ShipmentRules
{
    public const double MinWeightKg = 0.1;
    public const double MaxWeightKg = 70;
    public const int MaxNameLength = 100;
    public const int MaxAddressLength = 200;
    public const int MaxCityLength = 80;

    public static bool IsValidPhone(string? value) => value is not null && PhonePattern().IsMatch(value.Trim());

    [GeneratedRegex(@"^\+?[0-9][0-9 ()\-]{5,18}[0-9]$", RegexOptions.CultureInvariant)]
    private static partial Regex PhonePattern();
}
