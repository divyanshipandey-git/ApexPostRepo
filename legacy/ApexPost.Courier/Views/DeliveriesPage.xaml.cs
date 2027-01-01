using System;
using ApexPost.Courier.Models;
using ApexPost.Courier.ViewModels;
using Xamarin.Forms;
using Xamarin.Forms.Xaml;

namespace ApexPost.Courier.Views
{
    [XamlCompilation(XamlCompilationOptions.Compile)]
    public partial class DeliveriesPage : ContentPage
    {
        private readonly DeliveriesViewModel _viewModel;

        public DeliveriesPage()
        {
            InitializeComponent();
            _viewModel = new DeliveriesViewModel();
            BindingContext = _viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            if (_viewModel.Deliveries.Count == 0)
            {
                await _viewModel.LoadAsync();
            }
        }

        private async void OnItemTapped(object sender, ItemTappedEventArgs e)
        {
            if (e.Item is Delivery delivery)
            {
                ((ListView)sender).SelectedItem = null;
                await Navigation.PushAsync(new DeliveryDetailsPage(delivery));
            }
        }
    }
}
