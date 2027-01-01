using ApexPost.Courier.Models;
using ApexPost.Courier.ViewModels;
using Microsoft.Maui.Controls.Xaml;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.Views
{
    [XamlCompilation(XamlCompilationOptions.Compile)]
    public partial class DeliveryDetailsPage : ContentPage
    {
        public DeliveryDetailsPage(Delivery delivery)
        {
            InitializeComponent();
            BindingContext = new DeliveryDetailsViewModel(delivery);

            // Small platform note at the bottom of the page.
            // TODO Xamarin.Forms.Device.RuntimePlatform is no longer supported. Use Microsoft.Maui.Devices.DeviceInfo.Platform instead. For more details see https://learn.microsoft.com/en-us/dotnet/maui/migration/forms-projects#device-changes
                        FooterLabel.Text = Device.RuntimePlatform == Device.Android
                ? "Running on Android: " + ((DeliveryDetailsViewModel)BindingContext).DeviceText
                : "Running on " + Device.RuntimePlatform;
            FooterLabel.TextColor = Color.FromArgb("#64748B");
        }
    }
}
