namespace ApexPost.Branch.Models;

public enum NotificationSource
{
    /// <summary>A message sent from the Firebase Console.</summary>
    Push,

    /// <summary>The app's own message (changes sent, a conflict, the connection).</summary>
    App,
}

/// <summary>One entry of the Notifications page.</summary>
public sealed class AppNotification
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    /// <summary>The shipment to open when the notification is tapped, or null to open the Notifications page.</summary>
    public string? TrackingNumber { get; set; }

    public NotificationSource Source { get; set; }

    public DateTimeOffset ReceivedAtUtc { get; set; }

    public bool IsRead { get; set; }
}
