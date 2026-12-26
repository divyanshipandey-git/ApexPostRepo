using System.Text;
using System.Text.RegularExpressions;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>The result of checking one line of the file, before anything is sent to the API.</summary>
public sealed record CsvCheckedRow(CsvRecord Record, CsvRowState State, string Reason);

/// <summary>
/// Reads a shipments CSV (header line, then one shipment per line) and checks each line with the same simple rules
/// the form uses. The API still validates every row when it is created. Quoted values and "" inside quotes are supported.
/// </summary>
public static partial class CsvShipmentReader
{
    private static readonly string[] Columns =
    [
        "trackingNumber", "weightKg", "recipientName", "recipientPhone", "recipientAddress",
        "recipientCity", "recipientPostalCode", "recipientCountry", "specialInstructions", "declaredValue",
    ];

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex PhonePattern();

    /// <summary>Removes the spaces, dashes and brackets people type in a phone number and keeps a leading +.</summary>
    private static string PhoneDigits(string value) => new(value.Where(c => char.IsDigit(c) || c == '+').ToArray());

    [GeneratedRegex(@"^APX-\d{8}$")]
    private static partial Regex TrackingPattern();

    public static string HeaderLine => string.Join(",", Columns);

    public static (IReadOnlyList<CsvCheckedRow> Rows, string? Problem) Read(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Select((line, index) => (Line: line, Number: index + 1))
            .Where(item => !string.IsNullOrWhiteSpace(item.Line))
            .ToList();

        if (lines.Count == 0)
        {
            return ([], "The file is empty.");
        }

        var header = SplitLine(lines[0].Line).Select(h => h.Trim()).ToList();
        var missing = Columns.Where(column => !header.Contains(column, StringComparer.OrdinalIgnoreCase)).ToList();
        if (missing.Count > 0)
        {
            return ([], $"The first line must name the columns. Missing: {string.Join(", ", missing)}.");
        }

        var dataLines = lines.Skip(1).ToList();
        if (dataLines.Count == 0)
        {
            return ([], "The file has a header but no shipments.");
        }

        if (dataLines.Count > AppConstants.CsvMaxRows)
        {
            return ([], $"The file has {dataLines.Count} rows. One import accepts at most {AppConstants.CsvMaxRows}.");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<CsvCheckedRow>();
        foreach (var (line, number) in dataLines)
        {
            var cells = SplitLine(line);
            string Cell(string column)
            {
                var index = header.FindIndex(h => string.Equals(h, column, StringComparison.OrdinalIgnoreCase));
                return index >= 0 && index < cells.Count ? cells[index].Trim() : string.Empty;
            }

            var record = new CsvRecord(
                number,
                Cell("trackingNumber").ToUpperInvariant(),
                Cell("weightKg"),
                Cell("recipientName"),
                PhoneDigits(Cell("recipientPhone")),
                Cell("recipientAddress"),
                Cell("recipientCity"),
                Cell("recipientPostalCode"),
                Cell("recipientCountry"),
                Cell("specialInstructions"),
                Cell("declaredValue"));

            var reason = Check(record, seen);
            rows.Add(new CsvCheckedRow(record, reason is null ? CsvRowState.Valid : CsvRowState.Invalid, reason ?? "Ready to import"));
        }

        return (rows, null);
    }

    private static string? Check(CsvRecord record, HashSet<string> seen)
    {
        if (!TrackingPattern().IsMatch(record.TrackingNumber))
        {
            return "Tracking number must be APX- followed by 8 digits.";
        }

        if (!seen.Add(record.TrackingNumber))
        {
            return "This tracking number appears twice in the file.";
        }

        var weight = NumberReader.ParseNumber(record.WeightKg);
        if (weight is null || weight <= 0)
        {
            return "Weight must be a number above 0.";
        }

        if (string.IsNullOrWhiteSpace(record.RecipientName))
        {
            return "Recipient name is missing.";
        }

        if (string.IsNullOrWhiteSpace(record.RecipientPhone))
        {
            return "Recipient phone is missing.";
        }

        if (!PhonePattern().IsMatch(record.RecipientPhone))
        {
            return "Recipient phone must start with + and the country code, for example +15551234567.";
        }

        if (string.IsNullOrWhiteSpace(record.RecipientAddress))
        {
            return "Address is missing.";
        }

        if (string.IsNullOrWhiteSpace(record.RecipientCity))
        {
            return "City is missing.";
        }

        if (!string.IsNullOrWhiteSpace(record.DeclaredValue) && NumberReader.ParseNumber(record.DeclaredValue) is null)
        {
            return "Declared value must be a number.";
        }

        return null;
    }

    /// <summary>Builds the draft sent to the API for a row that passed the check.</summary>
    public static ShipmentDraft ToDraft(CsvRecord record) => new()
    {
        TrackingNumber = record.TrackingNumber,
        WeightKg = NumberReader.ParseNumber(record.WeightKg) ?? 0,
        RecipientName = record.RecipientName,
        RecipientPhone = record.RecipientPhone,
        RecipientAddress = record.RecipientAddress,
        RecipientCity = record.RecipientCity,
        RecipientPostalCode = string.IsNullOrWhiteSpace(record.RecipientPostalCode) ? null : record.RecipientPostalCode,
        RecipientCountry = string.IsNullOrWhiteSpace(record.RecipientCountry) ? "US" : record.RecipientCountry,
        SpecialInstructions = string.IsNullOrWhiteSpace(record.SpecialInstructions) ? null : record.SpecialInstructions,
        DeclaredValue = string.IsNullOrWhiteSpace(record.DeclaredValue) ? null : NumberReader.ParseNumber(record.DeclaredValue),
    };

    private static List<string> SplitLine(string line)
    {
        var cells = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        cells.Add(current.ToString());
        return cells;
    }
}

/// <summary>Number reading shared by the CSV import: a dot as the decimal separator, whatever the phone's language.</summary>
internal static class NumberReader
{
    public static double? ParseNumber(string text) =>
        double.TryParse(text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
}
