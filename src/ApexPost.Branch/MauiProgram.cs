using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Security;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;
using CommunityToolkit.Maui;
#if ANDROID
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

    // MAUI's built-in container: Shell creates a page through it, so a page gets its ViewModel and a ViewModel its services
    // through the constructor. The data service is created once; the typed client inside it is built by ApiClientFactory.
    private static void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<ISecureStore, MauiSecureStore>();
        services.AddSingleton<ILegacySettings, MauiLegacySettings>();
        services.AddSingleton<TokenStorageService>();
        services.AddSingleton<SessionState>();
        services.AddSingleton<ShipmentChangeNotifier>();

        // SWITCH: use InMemoryShipmentDataService for sample data (Week 7) or ApiShipmentDataService for the live API (Week 8).
        services.AddSingleton<IShipmentDataService>(provider =>
        {
            var session = provider.GetRequiredService<SessionState>();
            return new ApiShipmentDataService(ApiClientFactory.Create(ApiAddress.BaseUri, session), session);
            // return new InMemoryShipmentDataService(session);
        });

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
        services.AddTransient<SettingsPage>();
        services.AddTransient<SettingsViewModel>();
    }
}
