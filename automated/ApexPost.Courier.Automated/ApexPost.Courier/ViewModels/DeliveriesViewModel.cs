using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using ApexPost.Courier.Data;
using ApexPost.Courier.Models;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.ViewModels
{
    public class DeliveriesViewModel : BaseViewModel
    {
        private readonly DeliveryRepository _repository = new DeliveryRepository();
        private bool _isRefreshing;
        private string _clockText;
        private string _summary;

        public DeliveriesViewModel()
        {
            Deliveries = new ObservableCollection<Delivery>();
            RefreshCommand = new Command(async () => await LoadAsync());

            // The details page tells this list when a delivery was marked as delivered.
            MessagingCenter.Subscribe<DeliveryDetailsViewModel, Delivery>(this, "DeliveryDelivered", (sender, delivery) =>
            {
                Device.BeginInvokeOnMainThread(() => UpdateSummary());
            });

            // A clock in the header, updated every 30 seconds.
            // TODO Xamarin.Forms.Device.StartTimer is no longer supported. Use Microsoft.Maui.Dispatching.DispatcherExtensions.StartTimer instead. For more details see https://learn.microsoft.com/en-us/dotnet/maui/migration/forms-projects#device-changes
                        Device.StartTimer(TimeSpan.FromSeconds(30), () =>
            {
                ClockText = "Updated " + DateTime.Now.ToString("HH:mm");
                return true;
            });
        }

        public ObservableCollection<Delivery> Deliveries { get; }

        public ICommand RefreshCommand { get; }

        public bool IsRefreshing
        {
            get => _isRefreshing;
            set => SetProperty(ref _isRefreshing, value);
        }

        public string ClockText
        {
            get => _clockText;
            set => SetProperty(ref _clockText, value);
        }

        public string Summary
        {
            get => _summary;
            set => SetProperty(ref _summary, value);
        }

        public async Task LoadAsync()
        {
            IsRefreshing = true;
            var list = await _repository.GetTodayAsync();
            Device.BeginInvokeOnMainThread(() =>
            {
                Deliveries.Clear();
                foreach (var delivery in list)
                {
                    Deliveries.Add(delivery);
                }

                ClockText = "Updated " + DateTime.Now.ToString("HH:mm");
                UpdateSummary();
                IsRefreshing = false;
            });
        }

        private void UpdateSummary()
        {
            var done = 0;
            foreach (var delivery in Deliveries)
            {
                if (delivery.Delivered)
                {
                    done++;
                }
            }

            Summary = done + " of " + Deliveries.Count + " delivered";
        }
    }
}
