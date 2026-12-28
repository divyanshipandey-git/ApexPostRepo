using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Builds the end-of-day CSV from the day's intake records.</summary>
public static class ReportService
{
    public const string Header = "time,trackingNumber,condition,latitude,longitude,photo";

    public static string BuildCsv(IEnumerable<IntakeRecord> records)
    {
        var builder = new StringBuilder();
        builder.AppendLine(Header);
        foreach (var record in records)
        {
            builder.AppendJoin(',',
                Cell(record.ReceivedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                Cell(record.TrackingNumber),
                Cell(record.Condition.ToString()),
                Cell(record.Latitude?.ToString("F5", CultureInfo.InvariantCulture) ?? string.Empty),
                Cell(record.Longitude?.ToString("F5", CultureInfo.InvariantCulture) ?? string.Empty),
                Cell(record.HasPhoto ? "yes" : "no"));
            builder.AppendLine();
        }

        return builder.ToString();
    }

    /// <summary>
    /// Quotes a cell when needed. A cell that starts with = + - or @ is prefixed with an apostrophe so a spreadsheet
    /// never runs it as a formula (CSV injection).
    /// </summary>
    public static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
