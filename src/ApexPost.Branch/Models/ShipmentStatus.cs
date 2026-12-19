namespace ApexPost.Branch.Models;

/// <summary>Lifecycle of a shipment, in the order the API uses (the API decides which changes are allowed).</summary>
public enum ShipmentStatus
{
    Created = 0,
    PickedUp = 1,
    InTransit = 2,
    OutForDelivery = 3,
    Delivered = 4,
    Failed = 5,
}

/// <summary>Display text for a <see cref="ShipmentStatus"/>.</summary>
public static class ShipmentStatusText
{
    public static string For(ShipmentStatus status) => status switch
    {
        ShipmentStatus.Created => "Booked",
        ShipmentStatus.PickedUp => "Picked up",
        ShipmentStatus.InTransit => "In transit",
        ShipmentStatus.OutForDelivery => "Out for delivery",
        ShipmentStatus.Delivered => "Delivered",
        ShipmentStatus.Failed => "Failed",
        _ => status.ToString(),
    };
}
