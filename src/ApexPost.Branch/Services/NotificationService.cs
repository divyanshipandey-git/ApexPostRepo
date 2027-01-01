using ApexPost.Branch.Data;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The one place a notification is recorded: a message from the Firebase Console and the app's own messages (changes sent,
/// a conflict, the connection) are saved in the Couchbase notifications collection, shown as a banner at the top of the
/// screen, and counted as unread on the bottom bar. Works the same on Android and Windows.
/// </summary>
public sealed class NotificationService(NotificationRepository repository, TimeProvider clock)
{
    /// <summary>Raised for each new notification so the banner can show it. It may come from a background thread.</summary>
    public event Action<AppNotification>? BannerRequested;

    public AppNotification Post(string title, string body, string? trackingNumber = null, NotificationSource source = NotificationSource.App, bool showBanner = true)
    {
        var notification = new AppNotification
        {
            Title = title,
            Body = body,
            TrackingNumber = string.IsNullOrWhiteSpace(trackingNumber) ? null : trackingNumber.Trim(),
            Source = source,
            ReceivedAtUtc = clock.GetUtcNow(),
        };
        repository.Add(notification);
        if (showBanner)
        {
            BannerRequested?.Invoke(notification);
        }

        return notification;
    }

    public IReadOnlyList<AppNotification> All() => repository.All();

    public int UnreadCount() => repository.UnreadCount();

    public void MarkRead(string id) => repository.MarkRead(id);

    public void MarkAllRead() => repository.MarkAllRead();

    public void Clear() => repository.Clear();

    public ChangeSubscription Subscribe(Action onChanged) => repository.Subscribe(onChanged);
}
