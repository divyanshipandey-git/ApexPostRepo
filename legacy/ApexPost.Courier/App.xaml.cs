using ApexPost.Courier.Views;
using Xamarin.Forms;

namespace ApexPost.Courier
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            MainPage = new NavigationPage(new DeliveriesPage())
            {
                BarBackgroundColor = Color.FromHex("#1E3A8A"),
                BarTextColor = Color.White,
            };
        }

        public static void ShowFirstPage()
        {
            // Used after a reset: go back to the list.
            Application.Current.MainPage = new NavigationPage(new DeliveriesPage());
        }
    }
}
