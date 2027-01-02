using ApexPost.Courier.Views;

namespace ApexPost.Courier;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(nameof(DeliveryDetailsPage), typeof(DeliveryDetailsPage));
    }
}
