using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Plugin.Firebase.CloudMessaging;

namespace ApexPost.Branch;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <summary>High importance: a status change or other news about one shipment. Used by messages that do not name a channel.</summary>
    public const string ShipmentUpdatesChannel = "shipment_updates";

    /// <summary>Default importance: general announcements for the branch.</summary>
    public const string BranchAnnouncementsChannel = "branch_announcements";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Both channels exist before the first message can arrive; Android ignores a channel that already exists.
        CreateNotificationChannels();

        // The app may have been started by a tap on a notification.
        HandleIntent(Intent);
    }

    // SingleTop: a tap on a notification while the app is running delivers the intent here, not to OnCreate.
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleIntent(intent);
    }

    private static void HandleIntent(Intent? intent)
    {
        if (intent is not null)
        {
            FirebaseCloudMessagingImplementation.OnNewIntent(intent);
        }
    }

    private void CreateNotificationChannels()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O || GetSystemService(NotificationService) is not NotificationManager manager)
        {
            return;
        }

        manager.CreateNotificationChannel(new NotificationChannel(ShipmentUpdatesChannel, "Shipment updates", NotificationImportance.High)
        {
            Description = "News about a shipment, for example a new status.",
        });
        manager.CreateNotificationChannel(new NotificationChannel(BranchAnnouncementsChannel, "Branch announcements", NotificationImportance.Default)
        {
            Description = "General messages for your branch.",
        });
        FirebaseCloudMessagingImplementation.ChannelId = ShipmentUpdatesChannel;
    }
}
