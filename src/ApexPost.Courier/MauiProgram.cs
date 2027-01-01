using ApexPost.Courier.Data;
using ApexPost.Courier.Services;
using ApexPost.Courier.ViewModels;
using ApexPost.Courier.Views;
using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;

namespace ApexPost.Courier;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-SemiBold.ttf", "OpenSansSemibold");
            });

        RegisterServices(builder.Services);

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }

    // Every registration and why (also in WEEK10-DESIGN.md).
    private static void RegisterServices(IServiceCollection services)
    {
        // Platform services: stateless wrappers, one instance is enough.
        services.AddSingleton<IToastService, ToastService>();
        services.AddSingleton<IDeviceInfoService, DeviceInfoService>();
        services.AddSingleton<IFileShareService, FileShareService>();

        // The repository keeps which deliveries are done, so every page must see the same one.
        services.AddSingleton<DeliveryRepository>();

        // Shell creates a page when it is shown; a fresh page and view model each time avoids stale state.
        services.AddTransient<DeliveriesViewModel>();
        services.AddTransient<DeliveryDetailsViewModel>();
        services.AddTransient<DeliveriesPage>();
        services.AddTransient<DeliveryDetailsPage>();

        services.AddSingleton<AppShell>();
    }
}
