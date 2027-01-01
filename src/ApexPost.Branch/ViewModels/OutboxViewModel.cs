using System.Collections.ObjectModel;
using ApexPost.Branch.Data;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Sync;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>One change that has not reached the server, with what the page shows about it.</summary>
public sealed class OutboxItem(OutboxEntry entry, Action<string> keepServer, Action<string> sendMine, Action<string> discard)
{
    public OutboxEntry Entry { get; } = entry;

    public IRelayCommand KeepServerCommand { get; } = new RelayCommand(() => keepServer(entry.Id));

    public IRelayCommand SendMineAgainCommand { get; } = new RelayCommand(() => sendMine(entry.Id));

    public IRelayCommand DiscardCommand { get; } = new RelayCommand(() => discard(entry.Id));

    public string Title => Entry.Describe();

    public bool IsConflict => Entry.State == OutboxState.Conflict;

    public bool IsFailed => Entry.State == OutboxState.Failed;

    public bool IsWaiting => Entry.State == OutboxState.Pending;

    public string StateText => Entry.State switch
    {
        OutboxState.Conflict => "Conflict",
        OutboxState.Failed => "Refused",
        _ => Entry.Attempts == 0 ? "Waiting to send" : $"Waiting to send · tried {Entry.Attempts} times",
    };

    public string? Detail => Entry.State switch
    {
        OutboxState.Conflict => $"Your change: {Entry.RequestedStatus ?? "this change"}. On the server now: {Entry.ServerStatus ?? "a different version"}.",
        _ => Entry.LastError,
    };

    public string Saved => $"Saved on this phone {Entry.CreatedAtUtc.ToLocalTime():d MMM, HH:mm}";
}

/// <summary>
/// "Waiting to send": every change saved on the phone that the server has not accepted yet, the Send now button, and the choice
/// for a conflict (keep the server's version or send yours again). The list follows a Couchbase change listener while the page is open.
/// </summary>
public sealed partial class OutboxViewModel(OutboxService outbox, ConnectivityMonitor network) : ObservableObject
{
    private ChangeSubscription? _subscription;

    public ObservableCollection<OutboxItem> Items { get; } = [];

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WaitingText))]
    private int _waitingCount;

    public string WaitingText => $"Waiting to send ({WaitingCount})";

    public bool IsEmpty => Items.Count == 0;

    public string ConnectionText => network.IsOnline ? "Online" : "Offline: changes are sent when the connection is back";

    [RelayCommand]
    private void Appear()
    {
        _subscription?.Dispose();
        _subscription = outbox.Subscribe(() => MainThread.BeginInvokeOnMainThread(Reload));
        Reload();
    }

    [RelayCommand]
    private void Disappear()
    {
        _subscription?.Dispose();
        _subscription = null;
    }

    private void Reload()
    {
        Items.Clear();
        foreach (var entry in outbox.Entries())
        {
            Items.Add(new OutboxItem(entry, outbox.KeepServerVersion, outbox.SendMineAgain, outbox.Discard));
        }

        WaitingCount = Items.Count(i => i.IsWaiting);
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ConnectionText));
    }

    [RelayCommand]
    private async Task SendNowAsync() => Message = await outbox.SendNowAsync();
}
