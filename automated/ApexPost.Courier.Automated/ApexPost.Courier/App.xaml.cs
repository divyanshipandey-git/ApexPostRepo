using ApexPost.Courier.Views;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            MainPage = new NavigationPage(new DeliveriesPage())
            {
                BarBackgroundColor = Color.FromArgb("#1E3A8A"),
                BarTextColor = Colors.White,
            };
        }

        public static void ShowFirstPage()
        {
            // Used after a reset: go back to the list.
            Application.Current.MainPage = new NavigationPage(new DeliveriesPage());
        }
    }
}
