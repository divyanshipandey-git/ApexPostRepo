using System.Collections.ObjectModel;
using ApexPost.Courier.Data;
using ApexPost.Courier.Messages;
using ApexPost.Courier.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

public partial class DeliveriesViewModel : ObservableObject, IRecipient<DeliveryDeliveredMessage>
{
    private readonly DeliveryRepository _repository;
    private readonly IDispatcherTimer _clock;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _clockText = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    public DeliveriesViewModel(DeliveryRepository repository, IDispatcher dispatcher)
    {
        _repository = repository;

        // The header clock, every 30 seconds (replaces Device.StartTimer).
        _clock = dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(30);
        _clock.Tick += (_, _) => ClockText = $"Updated {DateTime.Now:HH:mm}";
    }

    public ObservableCollection<Delivery> Deliveries { get; } = [];

    /// <summary>The page calls this when it is shown: it starts the clock and listens for "delivered" messages.</summary>
    public void Start()
    {
        WeakReferenceMessenger.Default.Register(this);
        _clock.Start();
    }

    /// <summary>The page calls this when it goes away, so nothing keeps running or listening.</summary>
    public void Stop()
    {
        WeakReferenceMessenger.Default.UnregisterAll(this);
        _clock.Stop();
    }

    public void Receive(DeliveryDeliveredMessage message) => MainThread.BeginInvokeOnMainThread(UpdateSummary);

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsRefreshing = true;
        try
        {
            var list = await _repository.GetTodayAsync();
            Deliveries.Clear();
            foreach (var delivery in list)
            {
                Deliveries.Add(delivery);
            }

            ClockText = $"Updated {DateTime.Now:HH:mm}";
            UpdateSummary();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private static Task OpenAsync(Delivery delivery) =>
        Shell.Current.GoToAsync(nameof(Views.DeliveryDetailsPage), new Dictionary<string, object> { ["Delivery"] = delivery });

    private void UpdateSummary() => Summary = $"{Deliveries.Count(d => d.Delivered)} of {Deliveries.Count} delivered";
}
