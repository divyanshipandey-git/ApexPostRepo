using System.Threading.Tasks;
using System.Windows.Input;
using Acr.UserDialogs;
using ApexPost.Courier.Data;
using ApexPost.Courier.Models;
using ApexPost.Courier.Services;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.ViewModels
{
    public class DeliveryDetailsViewModel : BaseViewModel
    {
        private readonly DeliveryRepository _repository = new DeliveryRepository();
        private Delivery _delivery;

        public DeliveryDetailsViewModel(Delivery delivery)
        {
            _delivery = delivery;
            MarkDeliveredCommand = new Command(async () => await MarkDeliveredAsync());
            ShareCommand = new Command(async () => await ShareAsync());
        }

        public Delivery Delivery
        {
            get => _delivery;
            private set => SetProperty(ref _delivery, value);
        }

        public string DeviceText => DependencyService.Get<IDeviceInfoService>().Describe();

        public ICommand MarkDeliveredCommand { get; }

        public ICommand ShareCommand { get; }

        private async Task MarkDeliveredAsync()
        {
            var ok = await UserDialogs.Instance.ConfirmAsync("Mark " + Delivery.TrackingNumber + " as delivered?", "Confirm", "Yes", "No");
            if (!ok)
            {
                return;
            }

            _repository.MarkDelivered(Delivery);
            OnPropertyChanged();
            DependencyService.Get<IToastService>().Show("Marked as delivered");
            MessagingCenter.Send(this, "DeliveryDelivered", Delivery);
        }

        private Task ShareAsync()
        {
            var text = Delivery.TrackingNumber + ", " + Delivery.Recipient + ", " + Delivery.Address + " (" + Delivery.StatusText + ")";
            return DependencyService.Get<IFileShareService>().ShareTextAsync("Delivery summary", text);
        }

        private void OnPropertyChanged()
        {
            // Raise the change for the whole delivery so the status text and colour refresh.
            var copy = Delivery;
            Delivery = null;
            Delivery = copy;
        }
    }
}
