using ApexPost.Branch.Models;
using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>The notifications collection. Only the newest <see cref="Keep"/> messages are kept.</summary>
public sealed class NotificationRepository(CouchbaseDatabase database)
{
    public const int Keep = 50;

    private Collection Collection => database.Notifications;

    public void Add(AppNotification notification)
    {
        database.InTransaction(() =>
        {
            Collection.Save(new MutableDocument(notification.Id)
                .SetString("title", notification.Title)
                .SetString("body", notification.Body)
                .SetOptional("trackingNumber", notification.TrackingNumber)
                .SetString("source", notification.Source.ToString())
                .SetDate("receivedAtUtc", notification.ReceivedAtUtc)
                .SetBoolean("isRead", notification.IsRead)
                .Done());

            foreach (var old in Ids(newestFirst: true).Skip(Keep))
            {
                if (Collection.GetDocument(old) is { } doc)
                {
                    Collection.Delete(doc);
                }
            }
        });
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<AppNotification> All() => Ids(newestFirst: true)
        .Select(id => Collection.GetDocument(id)).OfType<Document>().Select(Read).ToList();

    public int UnreadCount()
    {
        using var query = database.CreateQuery($"SELECT COUNT(*) AS n FROM {CouchbaseDatabase.NotificationsName} WHERE isRead = false");
        return query.Execute().AllResults().FirstOrDefault()?.GetInt("n") ?? 0;
    }

    public void MarkRead(string id)
    {
        if (Collection.GetDocument(id)?.ToMutable() is { } doc && !doc.GetBoolean("isRead"))
        {
            Collection.Save(doc.SetBoolean("isRead", true).Done());
        }
    }

    public void MarkAllRead()
    {
        database.InTransaction(() =>
        {
            foreach (var id in Ids(newestFirst: true))
            {
                MarkRead(id);
            }
        });
    }

    public void Clear()
    {
        database.InTransaction(() =>
        {
            foreach (var id in Ids(newestFirst: true))
            {
                if (Collection.GetDocument(id) is { } doc)
                {
                    Collection.Delete(doc);
                }
            }
        });
    }

    public ChangeSubscription Subscribe(Action onChanged) => new(Collection, onChanged);

    private IEnumerable<string> Ids(bool newestFirst)
    {
        var order = newestFirst ? "DESC" : "ASC";
        using var query = database.CreateQuery($"SELECT META().id AS id FROM {CouchbaseDatabase.NotificationsName} ORDER BY receivedAtUtc {order}");
        return query.Execute().AllResults().Select(r => r.GetString("id")!).ToList();
    }

    private static AppNotification Read(Document doc) => new()
    {
        Id = doc.Id,
        Title = doc.GetString("title") ?? string.Empty,
        Body = doc.GetString("body") ?? string.Empty,
        TrackingNumber = doc.OptionalString("trackingNumber"),
        Source = Enum.Parse<NotificationSource>(doc.GetString("source") ?? nameof(NotificationSource.App)),
        ReceivedAtUtc = doc.GetDate("receivedAtUtc"),
        IsRead = doc.GetBoolean("isRead"),
    };
}
