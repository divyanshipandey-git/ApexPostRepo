using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The printable label of one shipment. Opened with label?trackingNumber=APX-12345678.</summary>
public sealed partial class LabelViewModel : ViewModelBase, IQueryAttributable
{
    private readonly IShipmentDataService _data;

    [ObservableProperty]
    private string _trackingNumber = string.Empty;

    [ObservableProperty]
    private string _recipientCity = string.Empty;

    [ObservableProperty]
    private double _weightKg;

    public LabelViewModel(IShipmentDataService data)
    {
        _data = data;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.TrackingNumber, out var value) && value is string text)
        {
            TrackingNumber = text;
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var shipment = await _data.GetShipmentAsync(TrackingNumber);
        RecipientCity = shipment.RecipientCity;
        WeightKg = shipment.WeightKg;
    });

    [RelayCommand]
    private Task BackAsync() => Navigator.GoToAsync("..");
}
