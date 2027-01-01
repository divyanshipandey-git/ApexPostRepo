using Plugin.Firebase.CloudMessaging;

namespace ApexPost.Branch.Services.Push;

public sealed partial class PushService
{
    private bool _attached;

    private static partial bool PlatformIsSupported() => true;

    private partial void PlatformAttach()
    {
        if (_attached)
        {
            return;
        }

        _attached = true;
        var messaging = CrossFirebaseCloudMessaging.Current;
        messaging.NotificationReceived += (_, e) => OnMessageReceived(e.Notification.Title, e.Notification.Body, e.Notification.Data);
        messaging.NotificationTapped += async (_, e) => await OnMessageTappedAsync(e.Notification.Title, e.Notification.Body, e.Notification.Data);
        messaging.TokenChanged += (_, e) => OnTokenRefreshed(e.Token);
    }

    // Firebase needs Google Play services; CheckIfValidAsync asks for an update or reports that it is missing.
    private partial async Task<bool> PlatformStartAsync()
    {
        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine($"Firebase is not available: {ex.GetType().Name}");
            return false;
        }
    }

    private partial async Task<string?> PlatformGetTokenAsync()
    {
        try
        {
            return await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private partial Task PlatformSubscribeAsync(string topic) => CrossFirebaseCloudMessaging.Current.SubscribeToTopicAsync(topic);

    private partial Task PlatformUnsubscribeAsync(string topic) => CrossFirebaseCloudMessaging.Current.UnsubscribeFromTopicAsync(topic);
}
