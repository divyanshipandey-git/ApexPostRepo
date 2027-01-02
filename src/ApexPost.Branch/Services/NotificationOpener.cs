using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Opens what a notification points at: the shipment's details page when it names a tracking number, otherwise the Notifications page.
/// It is used for a tap on the in-app banner, on a row of the Notifications page and on a message in the Android notification shade.
/// When the app was closed and is still signing in, the request waits and is carried out as soon as the Shell exists.
/// </summary>
public sealed class NotificationOpener(NotificationService notifications)
{
    private string? _waitingTrackingNumber;
    private bool _waitingForPage;

    /// <summary>Opens the notification. A tap also marks it read.</summary>
    public Task OpenAsync(AppNotification notification)
    {
        notifications.MarkRead(notification.Id);
        return OpenAsync(notification.TrackingNumber);
    }

    /// <summary>Opens the shipment with this tracking number, or the Notifications page when it is null or empty.</summary>
    public async Task OpenAsync(string? trackingNumber)
    {
        if (Shell.Current is null)
        {
            _waitingTrackingNumber = trackingNumber;
            _waitingForPage = true;
            return;
        }

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(trackingNumber))
            {
                await Shell.Current.GoToAsync(Routes.Absolute(Routes.Notifications));
            }
            else
            {
                await Shell.Current.GoToAsync(
                    $"{Routes.ShipmentDetails}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(trackingNumber.Trim())}");
            }
        });
    }

    /// <summary>Called when the Shell has been created after a sign-in: carries out a tap that came in before.</summary>
    public async Task ContinueWaitingAsync()
    {
        if (!_waitingForPage)
        {
            return;
        }

        var trackingNumber = _waitingTrackingNumber;
        _waitingForPage = false;
        _waitingTrackingNumber = null;
        await OpenAsync(trackingNumber);
    }
}
