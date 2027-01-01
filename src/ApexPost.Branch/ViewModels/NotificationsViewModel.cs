using System.Collections.ObjectModel;
using ApexPost.Branch.Data;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>One row of the Notifications page.</summary>
public sealed partial class NotificationItem(AppNotification notification, Func<NotificationItem, Task> open) : ObservableObject
{
    public AppNotification Notification { get; } = notification;

    /// <summary>A tap on the row: marks it read and opens its shipment (or nothing more for a message without one).</summary>
    public IAsyncRelayCommand OpenCommand { get; } = new AsyncRelayCommand<NotificationItem>(item => item is null ? Task.CompletedTask : open(item));

    public string Title => Notification.Title;

    public string Body => Notification.Body;

    public bool IsUnread => !Notification.IsRead;

    public bool IsRead => Notification.IsRead;

    public string Meta => $"{(Notification.Source == NotificationSource.Push ? "Message" : "App")} · {Notification.ReceivedAtUtc.ToLocalTime():d MMM, HH:mm}"
        + (Notification.TrackingNumber is { } tn ? $" · {tn}" : string.Empty);
}

/// <summary>
/// The Notifications page: the last 50 messages, newest first, with read and unread, Mark all read and Clear.
/// The list is kept up to date by a Couchbase change listener that exists only while the page is on screen.
/// </summary>
public sealed partial class NotificationsViewModel(NotificationService notifications, NotificationOpener opener) : ObservableObject
{
    private ChangeSubscription? _subscription;

    public ObservableCollection<NotificationItem> Items { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnreadText))]
    private int _unreadCount;

    public bool HasItems => Items.Count > 0;

    public bool IsEmpty => Items.Count == 0;

    public string UnreadText => UnreadCount == 1 ? "1 unread" : $"{UnreadCount} unread";

    [RelayCommand]
    private void Appear()
    {
        _subscription?.Dispose();
        _subscription = notifications.Subscribe(() => MainThread.BeginInvokeOnMainThread(Reload));
        Reload();
    }

    [RelayCommand]
    private void Disappear()
    {
        _subscription?.Dispose();
        _subscription = null;
    }

    private void Reload()
    {
        Items.Clear();
        foreach (var notification in notifications.All())
        {
            Items.Add(new NotificationItem(notification, item => opener.OpenAsync(item.Notification)));
        }

        UnreadCount = notifications.UnreadCount();
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void MarkAllRead() => notifications.MarkAllRead();

    [RelayCommand]
    private async Task ClearAsync()
    {
        if (Items.Count == 0)
        {
            return;
        }

        if (await Navigator.ConfirmAsync("Clear notifications", "Delete all notifications from this phone?", "Clear", "Cancel"))
        {
            notifications.Clear();
        }
    }
}
