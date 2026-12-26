using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The closed bag. It receives the whole <see cref="DispatchBag"/> object through ShellNavigationQueryParameters.</summary>
public sealed partial class BagSummaryViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Count), nameof(Limit), nameof(DuplicateCount), nameof(UnknownCount), nameof(StartedAt), nameof(ClosedAt), nameof(Duration))]
    private DispatchBag? _bag;

    public ObservableCollection<BagEntry> Items { get; } = [];

    public ObservableCollection<BagEntry> Rejected { get; } = [];

    public int Count => Bag?.Count ?? 0;

    public int Limit => Bag?.Limit ?? 0;

    public int DuplicateCount => Bag?.DuplicateCount ?? 0;

    public int UnknownCount => Bag?.UnknownCount ?? 0;

    public DateTimeOffset? StartedAt => Bag?.StartedAtUtc;

    public DateTimeOffset? ClosedAt => Bag?.ClosedAtUtc;

    public string Duration => Bag is null ? "-" : $"{(int)Bag.Duration.TotalMinutes} min {Bag.Duration.Seconds} s";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.Bag, out var value) && value is DispatchBag bag)
        {
            Bag = bag;
            Items.Clear();
            foreach (var item in bag.Items)
            {
                Items.Add(item);
            }

            Rejected.Clear();
            foreach (var item in bag.Rejected)
            {
                Rejected.Add(item);
            }
        }
    }

    // Two steps back: past the bag page to wherever the user came from.
    [RelayCommand]
    private Task DoneAsync() => Navigator.GoToAsync("../..");
}
