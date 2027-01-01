using ApexPost.Courier.Data;
using ApexPost.Courier.Messages;
using ApexPost.Courier.Models;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

public partial class DeliveryDetailsViewModel(
    DeliveryRepository repository,
    IToastService toast,
    IFileShareService share,
    IDeviceInfoService deviceInfo) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    private Delivery _delivery = new();

    public string FooterText => DeviceInfo.Current.Platform == DevicePlatform.Android
        ? $"Running on Android: {deviceInfo.Describe()}"
        : $"Running on {DeviceInfo.Current.Platform}: {deviceInfo.Describe()}";

    // Shell hands the selected delivery over when this page is opened.
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Delivery", out var value) && value is Delivery delivery)
        {
            Delivery = delivery;
        }
    }

    [RelayCommand]
    private async Task MarkDeliveredAsync()
    {
        var ok = await Shell.Current.DisplayAlertAsync("Confirm", $"Mark {Delivery.TrackingNumber} as delivered?", "Yes", "No");
        if (!ok)
        {
            return;
        }

        repository.MarkDelivered(Delivery);
        await toast.ShowAsync("Marked as delivered");
        WeakReferenceMessenger.Default.Send(new DeliveryDeliveredMessage(Delivery));
    }

    [RelayCommand]
    private Task ShareAsync() =>
        share.ShareTextAsync("Delivery summary", $"{Delivery.TrackingNumber}, {Delivery.Recipient}, {Delivery.Address} ({Delivery.StatusText})");
}
