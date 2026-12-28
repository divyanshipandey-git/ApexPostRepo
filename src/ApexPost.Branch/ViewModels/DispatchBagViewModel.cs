using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Messages;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>A titled list of bag entries, so the CollectionView can show "In the bag" and "Rejected" as groups.</summary>
public sealed class BagGroup : ObservableCollection<BagEntry>
{
    public BagGroup(string name) => Name = name;

    public string Name { get; }
}

/// <summary>
/// Building a dispatch bag. The scanner page (scanner?purpose=bag) sends every scanned number here as a request; this
/// ViewModel checks it (not a duplicate, a shipment the API knows, the bag not full), records it and answers, so the scanner
/// can show the result at once. "Close bag" passes the whole <see cref="DispatchBag"/> object to the summary page.
/// </summary>
public sealed partial class DispatchBagViewModel : ViewModelBase
{
    private static DispatchBagViewModel? _active;
    private readonly IShipmentDataService _data;
    private readonly BagGroup _accepted = new("In the bag");
    private readonly BagGroup _rejected = new("Rejected");
    private DispatchBag _bag = new(AppSettings.BagLimit);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress))]
    [NotifyCanExecuteChangedFor(nameof(CloseBagCommand))]
    private int _count;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress))]
    private int _limit = AppSettings.BagLimit;

    public DispatchBagViewModel(IShipmentDataService data)
    {
        _data = data;
        Groups = [_accepted, _rejected];
    }

    public ObservableCollection<BagGroup> Groups { get; }

    public double Progress => Limit == 0 ? 0 : Math.Min(1, (double)Count / Limit);

    /// <summary>Answers scan requests from the scanner page from now on. Only one bag listens at a time.</summary>
    [RelayCommand]
    private void Listen()
    {
        if (_active is not null && !ReferenceEquals(_active, this))
        {
            WeakReferenceMessenger.Default.UnregisterAll(_active);
        }

        _active = this;
        if (!WeakReferenceMessenger.Default.IsRegistered<BagScanRequest>(this))
        {
            WeakReferenceMessenger.Default.Register<DispatchBagViewModel, BagScanRequest>(
                this,
                static (recipient, message) => message.Reply(recipient.CheckAsync(message.TrackingNumber)));
        }
    }

    private void StopListening()
    {
        WeakReferenceMessenger.Default.UnregisterAll(this);
        if (ReferenceEquals(_active, this))
        {
            _active = null;
        }
    }

    private async Task<BagScanResult> CheckAsync(string trackingNumber)
    {
        BagEntry entry;
        if (_bag.Contains(trackingNumber))
        {
            entry = _bag.Reject(trackingNumber, BagEntryState.Duplicate, "Already scanned into this bag");
        }
        else if (_bag.IsFull)
        {
            entry = _bag.Reject(trackingNumber, BagEntryState.OverLimit, $"The bag is full ({_bag.Limit} parcels)");
        }
        else
        {
            entry = await KnownAsync(trackingNumber)
                ? _bag.Accept(trackingNumber)
                : _bag.Reject(trackingNumber, BagEntryState.Unknown, "No shipment with this number");
        }

        (entry.IsAccepted ? _accepted : _rejected).Insert(0, entry);
        Count = _bag.Count;
        return new BagScanResult(entry, _bag.Count, _bag.Limit);
    }

    private async Task<bool> KnownAsync(string trackingNumber)
    {
        try
        {
            await _data.GetShipmentAsync(trackingNumber);
            return true;
        }
        catch (Exception ex) when (ApiErrorMapper.From(ex).Kind == ApiErrorKind.NotFound)
        {
            return false;
        }
        catch (Exception ex)
        {
            ErrorMessage = ApiErrorMapper.From(ex).UserMessage;
            return false;
        }
    }

    [RelayCommand]
    private Task ScanAsync() => Navigator.GoToAsync($"{Routes.Scanner}?{QueryKeys.Purpose}={nameof(ScanPurpose.Bag)}");

    private bool CanClose() => Count > 0;

    [RelayCommand(CanExecute = nameof(CanClose))]
    private async Task CloseBagAsync()
    {
        _bag.Close();
        StopListening();
        await Navigator.GoToAsync(Routes.BagSummary, new ShellNavigationQueryParameters { { QueryKeys.Bag, _bag } });
    }

    [RelayCommand]
    private async Task DiscardAsync()
    {
        if (Count > 0 && !await Navigator.ConfirmAsync("Discard bag", "Throw away this bag and its scans?", "Discard", "Keep"))
        {
            return;
        }

        StopListening();
        await Navigator.GoToAsync("..");
    }
}
