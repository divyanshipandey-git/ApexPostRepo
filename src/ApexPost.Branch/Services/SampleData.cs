using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Fictional sample shipments and scans for <see cref="InMemoryShipmentDataService"/>. No real people or addresses.</summary>
internal static class SampleData
{
    private static readonly string[] Cities = ["Springfield", "Shelbyville", "Capital City", "Ogdenville", "North Haverbrook"];
    private static readonly string[] Names = ["Ada Example", "Ben Sample", "Cara Demo", "Dev Placeholder", "Eli Testcase", "Fay Fictional"];

    public static List<Shipment> CreateShipments(Dictionary<string, List<ScanEvent>> scans)
    {
        var statuses = Enum.GetValues<ShipmentStatus>();
        var now = DateTimeOffset.UtcNow;
        var list = new List<Shipment>();

        for (var i = 0; i < 24; i++)
        {
            var tracking = $"APX-{20260100 + i:D8}";
            var status = statuses[i % statuses.Length];
            var created = i < 6 ? now.AddHours(-1 - i) : now.AddDays(-(i / 3.0)).AddHours(-2);
            var city = Cities[i % Cities.Length];
            var scanList = CreateScans(tracking, status, created, city);
            scans[tracking] = scanList;

            list.Add(new Shipment
            {
                TrackingNumber = tracking,
                Status = status,
                WeightKg = Math.Round(0.8 + (i * 1.37 % 18), 2),
                RecipientName = Names[i % Names.Length],
                RecipientPhone = $"+1555010{i:D4}",
                RecipientAddress = $"{10 + i} Example Street",
                RecipientCity = city,
                RecipientPostalCode = $"{10000 + (i * 37 % 899)}",
                RecipientCountry = "US",
                SpecialInstructions = i % 4 == 0 ? "Leave at the front desk." : null,
                DeclaredValue = i % 3 == 0 ? 120 + (i * 10) : null,
                SurchargeAmount = 0,
                CreatedAtUtc = created,
                LastScanAtUtc = scanList.Count > 0 ? scanList[^1].ScannedAtUtc : null,
                ScanCount = scanList.Count,
                LatestScanLocation = scanList.Count > 0 ? scanList[^1].Location : null,
            });
        }

        return list;
    }

    private static List<ScanEvent> CreateScans(string tracking, ShipmentStatus status, DateTimeOffset created, string city)
    {
        var steps = new List<(string Type, string Location)>();
        if (status >= ShipmentStatus.PickedUp)
        {
            steps.Add(("Pickup", "Depot 1"));
        }

        if (status >= ShipmentStatus.InTransit)
        {
            steps.Add(("InTransit", "Sorting hub"));
        }

        if (status >= ShipmentStatus.OutForDelivery && status != ShipmentStatus.Failed)
        {
            steps.Add(("OutForDelivery", $"{city} branch"));
        }

        if (status == ShipmentStatus.Delivered)
        {
            steps.Add(("Delivered", $"{city} front door"));
        }

        if (status == ShipmentStatus.Failed)
        {
            steps.Add(("Failed", $"{city} front door"));
        }

        return steps
            .Select((step, index) => new ScanEvent
            {
                ScanId = $"scan::{tracking}-{index}",
                ScanType = step.Type,
                CourierId = $"COURIER-00{1 + (index % 2)}",
                Location = step.Location,
                ScannedAtUtc = created.AddMinutes(20 * (index + 1)),
                Notes = step.Type == "Failed" ? "Nobody home." : null,
                RecipientSignature = step.Type == "Delivered" ? "A. Example" : null,
            })
            .ToList();
    }
}
