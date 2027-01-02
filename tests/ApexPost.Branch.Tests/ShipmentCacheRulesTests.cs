using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Sync;

namespace ApexPost.Branch.Tests;

public sealed class ShipmentCacheRulesTests
{
    private static Shipment Sample(string tracking = "APX-20260101", ShipmentStatus status = ShipmentStatus.Created, string city = "Derby", int day = 1) => new()
    {
        TrackingNumber = tracking,
        Status = status,
        WeightKg = 2.5,
        RecipientName = "Jane Example",
        RecipientPhone = "+15550100",
        RecipientAddress = "1 Example Street",
        RecipientCity = city,
        RecipientPostalCode = "DE1 1AA",
        RecipientCountry = "GB",
        SpecialInstructions = "[Branch: Derby] leave at the side door",
        DeclaredValue = 120,
        CreatedAtUtc = new DateTimeOffset(2026, 12, day, 9, 0, 0, TimeSpan.Zero),
    };

    private static CachedShipment Cached(Shipment s) => new(ShipmentCacheRules.ForStorage(s), null, DateTimeOffset.UtcNow);

    [Fact]
    public void ForStorage_MasksNamePhoneAndDropsAddressPostalCodeValueAndInstructions()
    {
        var stored = ShipmentCacheRules.ForStorage(Sample());

        Assert.Equal("Jane E.", stored.RecipientName);
        Assert.Equal("••••0100", stored.RecipientPhone);
        Assert.Equal(ShipmentCacheRules.AddressNotKept, stored.RecipientAddress);
        Assert.Null(stored.RecipientPostalCode);
        Assert.Null(stored.DeclaredValue);
        Assert.Equal("[Branch: Derby]", stored.SpecialInstructions);
        Assert.DoesNotContain("side door", stored.SpecialInstructions);
        Assert.Equal("APX-20260101", stored.TrackingNumber);
        Assert.Equal("Derby", stored.RecipientCity);
    }

    [Theory]
    [InlineData("Jane Example", "Jane E.")]
    [InlineData("Mary Ann Smith", "Mary S.")]
    [InlineData("Madonna", "Madonna")]
    public void MaskName_KeepsTheFirstNameAndTheLastInitial(string name, string expected) =>
        Assert.Equal(expected, ShipmentCacheRules.MaskName(name));

    [Theory]
    [InlineData("+44 7700 900123", "••••0123")]
    [InlineData("123", "••••")]
    public void MaskPhone_KeepsOnlyTheLastFourDigits(string phone, string expected) =>
        Assert.Equal(expected, ShipmentCacheRules.MaskPhone(phone));

    [Fact]
    public void Page_FiltersByStatusAndCity_NewestFirst()
    {
        var rows = new[]
        {
            Cached(Sample("APX-00000001", ShipmentStatus.Created, "Derby", 1)),
            Cached(Sample("APX-00000002", ShipmentStatus.InTransit, "Derby", 3)),
            Cached(Sample("APX-00000003", ShipmentStatus.InTransit, "Leeds", 2)),
            Cached(Sample("APX-00000004", ShipmentStatus.InTransit, "Derby", 2)),
        };

        var page = ShipmentCacheRules.Page(rows, new ShipmentQuery { Status = ShipmentStatus.InTransit, City = "derby", PageSize = 10 });

        Assert.Equal(["APX-00000002", "APX-00000004"], page.Items.Select(s => s.TrackingNumber));
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(1, page.TotalPages);
    }

    [Fact]
    public void Page_SplitsIntoPages()
    {
        var rows = Enumerable.Range(1, 5).Select(i => Cached(Sample($"APX-0000000{i}", day: i))).ToList();

        var second = ShipmentCacheRules.Page(rows, new ShipmentQuery { Page = 2, PageSize = 2 });

        Assert.Equal(["APX-00000003", "APX-00000002"], second.Items.Select(s => s.TrackingNumber));
        Assert.Equal(3, second.TotalPages);
        Assert.Equal(5, second.TotalCount);
    }

    [Fact]
    public void Page_WithNothingCached_IsOneEmptyPage()
    {
        var page = ShipmentCacheRules.Page([], new ShipmentQuery());

        Assert.Empty(page.Items);
        Assert.Equal(1, page.TotalPages);
    }

    [Fact]
    public void Dashboard_CountsFromTheCache()
    {
        var rows = new[]
        {
            Cached(Sample("APX-00000001", ShipmentStatus.Delivered, day: 1)),
            Cached(Sample("APX-00000002", ShipmentStatus.InTransit, day: 20)),
            Cached(Sample("APX-00000003", ShipmentStatus.Failed, day: 20)),
        };

        var summary = ShipmentCacheRules.Dashboard(rows, new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(2, summary.CreatedToday);
        Assert.Equal(1, summary.InTransit);
        Assert.Equal(1, summary.Delivered);
        Assert.Equal(1, summary.Failed);
    }
}
