using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Device;

namespace ApexPost.Branch.ViewModels;

/// <summary>The ApexPost branches sorted by distance from where the device is. Without a position the list is alphabetical.</summary>
public sealed partial class BranchFinderViewModel : ViewModelBase
{
    private readonly BranchDirectory _directory;

    [ObservableProperty]
    private string _statusText = "Finding your position...";

    [ObservableProperty]
    private bool _hasPosition;

    [ObservableProperty]
    private BranchDistance? _selected;

    public BranchFinderViewModel(BranchDirectory directory)
    {
        _directory = directory;
    }

    public ObservableCollection<BranchDistance> Branches { get; } = [];

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var (fix, problem) = await LocationService.GetFixAsync();
            IReadOnlyList<BranchDistance> items;
            if (fix is null)
            {
                HasPosition = false;
                StatusText = $"{problem} Showing the branches without distances.";
                var all = await _directory.GetAllAsync();
                items = all.OrderBy(b => b.Name).Select(b => new BranchDistance(b, double.NaN)).ToList();
            }
            else
            {
                HasPosition = true;
                StatusText = "Nearest branches first.";
                items = await _directory.SortByDistanceAsync(fix.Latitude, fix.Longitude);
            }

            Branches.Clear();
            foreach (var item in items)
            {
                Branches.Add(item);
            }
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or FileNotFoundException)
        {
            ErrorMessage = "The list of branches could not be read.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ShowDetailsAsync(BranchDistance? item)
    {
        if (item is null)
        {
            return;
        }

        var distance = double.IsNaN(item.Metres) ? string.Empty : $"\nDistance: {Converters.DistanceConverter.Format(item.Metres, System.Globalization.CultureInfo.CurrentCulture)}";
        await Navigator.AlertAsync(
            item.Branch.Name,
            $"{item.Branch.Address}, {item.Branch.City}\nPhone: {item.Branch.Phone}\nOpen: {item.Branch.Hours}{distance}");
        Selected = null;
    }

    [RelayCommand]
    private Task BackAsync() => Navigator.GoToAsync("..");
}
