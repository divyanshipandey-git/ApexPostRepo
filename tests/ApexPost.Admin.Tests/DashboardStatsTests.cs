using ApexPost.Admin.Services;
using ApexPost.Client;
using Xunit;

namespace ApexPost.Admin.Tests;

public sealed class DashboardStatsTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static V2ShipmentSummary Shipment(string city, DateTime createdUtc, double weight) => new()
    {
        TrackingNumber = "APX-00000001",
        Recipient = new V2RecipientInfo { City = city },
        CreatedAtUtc = new DateTimeOffset(createdUtc, TimeSpan.Zero),
        WeightKg = weight
    };

    [Fact]
    public void Totals_and_success_rate_come_from_the_status_counts()
    {
        var counts = new Dictionary<ShipmentStatus, int>
        {
            [ShipmentStatus.Created] = 2, [ShipmentStatus.PickedUp] = 1, [ShipmentStatus.InTransit] = 3,
            [ShipmentStatus.OutForDelivery] = 1, [ShipmentStatus.Delivered] = 6, [ShipmentStatus.Failed] = 2
        };

        var stats = DashboardStats.Compute(counts, [], Today);

        Assert.Equal(15, stats.Total);
        Assert.Equal(5, stats.InProgress);
        Assert.Equal(6, stats.Delivered);
        Assert.Equal(2, stats.Failed);
        Assert.Equal(75.0, stats.DeliverySuccessPercent);
    }

    [Fact]
    public void Success_rate_is_not_available_before_any_shipment_has_finished()
    {
        var stats = DashboardStats.Compute(new Dictionary<ShipmentStatus, int> { [ShipmentStatus.Created] = 4 }, [], Today);

        Assert.Null(stats.DeliverySuccessPercent);
        Assert.Equal(0, stats.AverageWeightKg);
    }

    [Fact]
    public void Per_day_covers_seven_days_ending_today_and_counts_only_matching_days()
    {
        var sample = new[]
        {
            Shipment("Leeds", new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc), 1),
            Shipment("Leeds", new DateTime(2026, 12, 14, 23, 0, 0, DateTimeKind.Utc), 3),
            Shipment("Hull", new DateTime(2026, 12, 12, 8, 0, 0, DateTimeKind.Utc), 2),
            Shipment("Hull", new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc), 2) // outside the window
        };

        var stats = DashboardStats.Compute(new Dictionary<ShipmentStatus, int>(), sample, Today);

        Assert.Equal(7, stats.PerDay.Count);
        Assert.Equal("08 Dec", stats.PerDay[0].Label);
        Assert.Equal("14 Dec", stats.PerDay[^1].Label);
        Assert.Equal(2, stats.PerDay[^1].Value);
        Assert.Equal(1, stats.PerDay.Single(d => d.Label == "12 Dec").Value);
        Assert.Equal(3, stats.PerDay.Sum(d => d.Value));
        Assert.Equal(4, stats.SampleSize);
        Assert.Equal(2.0, stats.AverageWeightKg);
    }

    [Fact]
    public void Top_cities_are_grouped_case_insensitively_and_ordered_by_count_then_name()
    {
        var created = new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);
        var sample = new[]
        {
            Shipment("leeds", created, 1), Shipment("Leeds", created, 1), Shipment("Hull", created, 1),
            Shipment("York", created, 1), Shipment(" ", created, 1)
        };

        var stats = DashboardStats.Compute(new Dictionary<ShipmentStatus, int>(), sample, Today, topCityCount: 2);

        Assert.Equal(2, stats.TopCities.Count);
        Assert.Equal(2, stats.TopCities[0].Value);
        Assert.Equal("Hull", stats.TopCities[1].Label);
    }
}
