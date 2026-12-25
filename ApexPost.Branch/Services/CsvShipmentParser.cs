using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed record CsvParseResult(IReadOnlyList<CsvImportRow> Rows, string? FileError)
{
    public IEnumerable<CsvImportRow> ValidRows => Rows.Where(row => row.State == CsvRowState.Valid);

    public IEnumerable<CsvImportRow> InvalidRows => Rows.Where(row => row.State == CsvRowState.Invalid);
}

/// <summary>
/// Reads a shipments CSV for UC5 and checks every row on the device before anything is sent to the API.
/// <list type="bullet">
/// <item>First line: the header with the six column names (any order, case does not matter):
/// TrackingNumber, WeightKg, RecipientName, RecipientPhone, RecipientAddress, RecipientCity.</item>
/// <item>Fields may be quoted ("Flat 2, North Street"); a quote inside a quoted field is written twice.</item>
/// <item>Weight uses a dot (2.5), whatever the phone's language.</item>
/// <item>A row that breaks a rule is marked invalid with the reason, and the other rows still go through (decision D5).
/// The same tracking number twice in the file: the second one is invalid. Rows after <see cref="MaxRows"/> are skipped.</item>
/// <item>The API checks every value again and can still answer 400 or 409 (for example a tracking number that already exists).</item>
/// </list>
/// </summary>
public sealed class CsvShipmentParser
{
    /// <summary>Decision D5: the most data rows one import takes.</summary>
    public const int MaxRows = 200;

    private static readonly string[] Columns =
    [
        ShipmentFields.TrackingNumber, ShipmentFields.WeightKg, ShipmentFields.RecipientName,
        ShipmentFields.RecipientPhone, ShipmentFields.RecipientAddress, ShipmentFields.RecipientCity
    ];

    public CsvParseResult Parse(string text)
    {
        var lines = SplitRecords(text);
        var headerIndex = lines.FindIndex(line => line.Fields.Any(field => field.Length > 0));
        if (headerIndex < 0)
            return new CsvParseResult([], "The file is empty.");

        var header = lines[headerIndex];
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Fields.Count; i++)
            positions[header.Fields[i].Trim()] = i;
        var missing = Columns.Where(column => !positions.ContainsKey(column)).ToList();
        if (missing.Count > 0)
            return new CsvParseResult([], $"The header is missing: {string.Join(", ", missing)}. Expected: {string.Join(",", Columns)}.");

        var rows = new List<CsvImportRow>();
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var dataRows = 0;
        foreach (var line in lines.Skip(headerIndex + 1))
        {
            if (line.Fields.All(field => field.Trim().Length == 0))
                continue;
            dataRows++;
            string Field(string column) => positions[column] < line.Fields.Count ? line.Fields[positions[column]].Trim() : "";

            var trackingNumber = TrackingNumbers.Normalise(Field(ShipmentFields.TrackingNumber));
            if (dataRows > MaxRows)
            {
                rows.Add(Invalid(line.LineNumber, trackingNumber, $"Skipped: one import takes at most {MaxRows} rows."));
                continue;
            }

            var problems = new List<string>();
            if (trackingNumber.Length == 0)
                problems.Add("Tracking number is missing.");
            else if (!TrackingNumbers.IsValid(trackingNumber))
                problems.Add(TrackingNumbers.FormatMessage);
            else if (seen.TryGetValue(trackingNumber, out var firstLine))
                problems.Add($"Same tracking number as line {firstLine}.");

            var weightText = Field(ShipmentFields.WeightKg);
            double weight = 0;
            if (weightText.Length == 0)
                problems.Add("Weight is missing.");
            else if (!double.TryParse(weightText, NumberStyles.Float, CultureInfo.InvariantCulture, out weight))
                problems.Add($"Weight \"{weightText}\" is not a number (use a dot, for example 2.5).");
            else if (weight < ShipmentRules.MinWeightKg || weight > ShipmentRules.MaxWeightKg)
                problems.Add($"The weight must be between {ShipmentRules.MinWeightKg} and {ShipmentRules.MaxWeightKg} kg.");

            var name = Field(ShipmentFields.RecipientName);
            var phone = Field(ShipmentFields.RecipientPhone);
            var address = Field(ShipmentFields.RecipientAddress);
            var city = Field(ShipmentFields.RecipientCity);
            CheckText(problems, "Recipient name", name, ShipmentRules.MaxNameLength);
            if (phone.Length == 0)
                problems.Add("Phone is missing.");
            else if (!ShipmentRules.IsValidPhone(phone))
                problems.Add("The phone number is not valid.");
            CheckText(problems, "Address", address, ShipmentRules.MaxAddressLength);
            CheckText(problems, "City", city, ShipmentRules.MaxCityLength);

            if (TrackingNumbers.IsValid(trackingNumber) && !seen.ContainsKey(trackingNumber))
                seen[trackingNumber] = line.LineNumber;

            if (problems.Count > 0)
            {
                rows.Add(Invalid(line.LineNumber, trackingNumber, string.Join(" ", problems)));
                continue;
            }

            var draft = new ShipmentDraft
            {
                TrackingNumber = trackingNumber,
                WeightKg = weight,
                RecipientName = name,
                RecipientPhone = phone,
                RecipientAddress = address,
                RecipientCity = city
            };
            rows.Add(new CsvImportRow(line.LineNumber, trackingNumber, draft, CsvRowState.Valid, "Ready to import"));
        }

        return rows.Count == 0
            ? new CsvParseResult(rows, "The file has a header but no data rows.")
            : new CsvParseResult(rows, null);
    }

    private static CsvImportRow Invalid(int lineNumber, string trackingNumber, string reason) =>
        new(lineNumber, trackingNumber.Length == 0 ? "(no tracking number)" : trackingNumber, null, CsvRowState.Invalid, reason);

    private static void CheckText(List<string> problems, string label, string value, int maxLength)
    {
        if (value.Length == 0)
            problems.Add($"{label} is missing.");
        else if (value.Length > maxLength)
            problems.Add($"{label} is longer than {maxLength} characters.");
    }

    private sealed record CsvLine(int LineNumber, List<string> Fields);

    /// <summary>Splits the text into records and fields (RFC 4180: quoted fields may contain commas, quotes and line breaks).</summary>
    private static List<CsvLine> SplitRecords(string text)
    {
        var records = new List<CsvLine>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var recordLine = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    if (c == '\n')
                        line++;
                    field.Append(c);
                }
                continue;
            }

            switch (c)
            {
                case '"' when field.Length == 0:
                    inQuotes = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    records.Add(new CsvLine(recordLine, fields));
                    fields = [];
                    line++;
                    recordLine = line;
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add(new CsvLine(recordLine, fields));
        }

        // A UTF-8 byte order mark at the start would stick to the first column name.
        if (records.Count > 0 && records[0].Fields.Count > 0)
            records[0].Fields[0] = records[0].Fields[0].TrimStart('\uFEFF');
        return records;
    }
}
