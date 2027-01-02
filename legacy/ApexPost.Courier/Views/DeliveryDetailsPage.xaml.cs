using ApexPost.Courier.Models;
using ApexPost.Courier.ViewModels;
using Xamarin.Forms;
using Xamarin.Forms.Xaml;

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
            FooterLabel.Text = Device.RuntimePlatform == Device.Android
                ? "Running on Android: " + ((DeliveryDetailsViewModel)BindingContext).DeviceText
                : "Running on " + Device.RuntimePlatform;
            FooterLabel.TextColor = Color.FromHex("#64748B");
        }
    }
}
