using ApexPost.Branch.Data;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Push;
using ApexPost.Branch.Services.Security;
using ApexPost.Branch.Services.Sync;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;
using CommunityToolkit.Maui;
using Microsoft.Maui.LifecycleEvents;
#if ANDROID
using Plugin.Firebase.Core.Platforms.Android;
using ZXing.Net.Maui.Controls;
#endif
using Microsoft.Extensions.Logging;

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
#if ANDROID
            .UseBarcodeReader()
#endif
#if ANDROID
            // Firebase starts once, when the Android activity is created (it reads google-services.json, which is not in the repository).
            .ConfigureLifecycleEvents(events => events.AddAndroid(android => android.OnCreate((activity, _) => StartFirebase(activity))))
#endif
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-SemiBold.ttf", "OpenSansSemibold");
            });

        HandlerCustomizations.Register();
        RouteRegistry.Register();
        RegisterServices(builder.Services);

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }

#if ANDROID
    private static void StartFirebase(Android.App.Activity activity)
    {
        try
        {
            CrossFirebase.Initialize(activity, () => Platform.CurrentActivity!);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // No google-services.json (for example a fresh clone): the app still runs, push messages are unavailable.
            System.Diagnostics.Debug.WriteLine($"Firebase did not start: {ex.GetType().Name}");
        }
    }
#endif

    // MAUI's built-in container: Shell creates a page through it, so a page gets its ViewModel and a ViewModel its services
    // through the constructor. The data service is created once; the typed client inside it is built by ApiClientFactory.
    private static void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<ISecureStore, MauiSecureStore>();
        services.AddSingleton<ILegacySettings, MauiLegacySettings>();
        services.AddSingleton<TokenStorageService>();
        services.AddSingleton<SessionState>();
        services.AddSingleton<ShipmentChangeNotifier>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ShipmentVersionStore>();

        // On-device database (Couchbase Lite): one instance for the whole app, closed when the container is disposed.
        services.AddSingleton<CouchbaseDatabase>();
        services.AddSingleton<ShipmentCacheRepository>();
        services.AddSingleton<IntakeRepository>();
        services.AddSingleton<OutboxRepository>();
        services.AddSingleton<NotificationRepository>();
        services.AddSingleton<MetaRepository>();

        // SWITCH: use InMemoryShipmentDataService for sample data (Week 7) or the live API (Week 8) wrapped by the offline layer (Week 10).
        services.AddSingleton<ApiShipmentDataService>(provider =>
        {
            var session = provider.GetRequiredService<SessionState>();
            var http = ApiClientFactory.CreateHttpClient(ApiAddress.BaseUri, session, provider.GetRequiredService<ShipmentVersionStore>());
            return new ApiShipmentDataService(ApiClientFactory.CreateClient(http), session);
            // return new InMemoryShipmentDataService(session);
        });
        services.AddSingleton<HttpOutboxTransport>(provider =>
            new HttpOutboxTransport(
                ApiClientFactory.CreateHttpClient(ApiAddress.BaseUri, provider.GetRequiredService<SessionState>(), null),
                provider.GetRequiredService<TokenStorageService>()));
        services.AddSingleton<ConnectivityMonitor>();
        services.AddSingleton<NotificationService>();
        services.AddSingleton<OutboxService>();
        services.AddSingleton<OfflineShipmentDataService>(provider => new OfflineShipmentDataService(
            provider.GetRequiredService<ApiShipmentDataService>(),
            provider.GetRequiredService<ShipmentCacheRepository>(),
            provider.GetRequiredService<OutboxRepository>(),
            provider.GetRequiredService<MetaRepository>(),
            provider.GetRequiredService<CouchbaseDatabase>(),
            provider.GetRequiredService<ShipmentVersionStore>(),
            provider.GetRequiredService<OutboxService>(),
            provider.GetRequiredService<ConnectivityMonitor>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IShipmentDataService>(provider => provider.GetRequiredService<OfflineShipmentDataService>());
        services.AddSingleton<IShipmentCache>(provider => provider.GetRequiredService<OfflineShipmentDataService>());

        services.AddTransient<AppShell>();
        services.AddTransient<ShellViewModel>();

        services.AddTransient<DashboardPage>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<ShipmentsPage>();
        services.AddTransient<ShipmentListViewModel>();
        services.AddTransient<ShipmentDetailsPage>();
        services.AddTransient<ShipmentDetailsViewModel>();
        services.AddTransient<ShipmentEditPage>();
        services.AddTransient<ShipmentEditViewModel>();
        services.AddSingleton<IntakeStore>();
        services.AddSingleton<BranchDirectory>();
        services.AddTransient<BranchFinderPage>();
        services.AddTransient<BranchFinderViewModel>();
        services.AddTransient<DayReportPage>();
        services.AddTransient<DayReportViewModel>();
        services.AddTransient<CsvImportPage>();
        services.AddTransient<CsvImportViewModel>();
        services.AddTransient<DispatchBagPage>();
        services.AddTransient<DispatchBagViewModel>();
        services.AddTransient<BagSummaryPage>();
        services.AddTransient<BagSummaryViewModel>();
        services.AddTransient<LabelPage>();
        services.AddTransient<LabelViewModel>();
        services.AddTransient<IntakePage>();
        services.AddTransient<IntakeViewModel>();
        services.AddTransient<ScannerPage>();
        services.AddTransient<ScannerViewModel>();
        services.AddSingleton<NotificationOpener>();
        services.AddSingleton<PushService>();
        services.AddTransient<NotificationsPage>();
        services.AddTransient<NotificationsViewModel>();
        services.AddTransient<OutboxPage>();
        services.AddTransient<OutboxViewModel>();
        services.AddTransient<SettingsPage>();
        services.AddTransient<SettingsViewModel>();
    }
}
