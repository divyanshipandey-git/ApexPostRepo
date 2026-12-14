using ApexPost.Client;

namespace ApexPost.Admin.Services;

/// <summary>One bar or slice of a chart.</summary>
/// <param name="Label">Text shown under, next to or in the legend of the mark.</param>
/// <param name="Value">The number the mark represents.</param>
/// <param name="CssClass">Class that sets the colour (see <c>app.css</c>).</param>
public sealed record ChartItem(string Label, int Value, string CssClass);

/// <summary>Figures shown on the dashboard, computed from what the API returned (the admin panel has no other data source).</summary>
public sealed record DashboardStats(
    int Total,
    int InProgress,
    int Delivered,
    int Failed,
    double? DeliverySuccessPercent,
    double AverageWeightKg,
    IReadOnlyList<ChartItem> PerDay,
    IReadOnlyList<ChartItem> TopCities,
    int SampleSize)
{
    /// <summary>
    /// Builds the figures. <paramref name="counts"/> are exact totals per status (one API call per status);
    /// <paramref name="sample"/> is the most recent shipments, used for the per-day, city and weight figures.
    /// </summary>
    public static DashboardStats Compute(
        IReadOnlyDictionary<ShipmentStatus, int> counts,
        IReadOnlyCollection<V2ShipmentSummary> sample,
        DateOnly today,
        int days = 7,
        int topCityCount = 5)
    {
        var total = counts.Values.Sum();
        var delivered = counts.GetValueOrDefault(ShipmentStatus.Delivered);
        var failed = counts.GetValueOrDefault(ShipmentStatus.Failed);
        var inProgress = counts.GetValueOrDefault(ShipmentStatus.PickedUp)
            + counts.GetValueOrDefault(ShipmentStatus.InTransit)
            + counts.GetValueOrDefault(ShipmentStatus.OutForDelivery);
        double? successPercent = delivered + failed > 0 ? Math.Round(100.0 * delivered / (delivered + failed), 1) : null;

        var perDay = new List<ChartItem>();
        for (var offset = days - 1; offset >= 0; offset--)
        {
            var day = today.AddDays(-offset);
            var count = sample.Count(s => DateOnly.FromDateTime(s.CreatedAtUtc.UtcDateTime) == day);
            perDay.Add(new ChartItem(day.ToString("dd MMM", System.Globalization.CultureInfo.InvariantCulture), count, "c-brand"));
        }

        var topCities = sample
            .Where(s => !string.IsNullOrWhiteSpace(s.Recipient?.City))
            .GroupBy(s => s.Recipient.City.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new ChartItem(g.Key, g.Count(), "c-brand"))
            .OrderByDescending(c => c.Value).ThenBy(c => c.Label, StringComparer.OrdinalIgnoreCase)
            .Take(topCityCount)
            .ToList();

        var averageWeight = sample.Count == 0 ? 0 : Math.Round(sample.Average(s => s.WeightKg), 2);
        return new DashboardStats(total, inProgress, delivered, failed, successPercent, averageWeight, perDay, topCities, sample.Count);
    }
}
