using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>How many parcels were received in one condition today.</summary>
public sealed record ConditionCount(ParcelCondition Condition, int Count);

/// <summary>The end-of-day report: the summary first, then the rows, then export to a CSV file the user chooses.</summary>
public sealed partial class DayReportViewModel : ViewModelBase
{
    private readonly IntakeStore _store;
    private IReadOnlyList<IntakeRecord> _records = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private int _total;

    [ObservableProperty]
    private string _statusText = string.Empty;

    public DayReportViewModel(IntakeStore store)
    {
        _store = store;
    }

    public DateTime Day { get; } = DateTime.Today;

    public ObservableCollection<ConditionCount> Summary { get; } = [];

    public ObservableCollection<IntakeRecord> Rows { get; } = [];

    [RelayCommand]
    private async Task LoadAsync()
    {
        _records = await _store.ListForDayAsync(Day);
        Summary.Clear();
        foreach (var condition in Enum.GetValues<ParcelCondition>())
        {
            Summary.Add(new ConditionCount(condition, _records.Count(r => r.Condition == condition)));
        }

        Rows.Clear();
        foreach (var record in _records)
        {
            Rows.Add(record);
        }

        Total = _records.Count;
    }

    private bool CanExport() => Total > 0;

    [RelayCommand(CanExecute = nameof(CanExport), AllowConcurrentExecutions = false)]
    private async Task ExportAsync(CancellationToken cancellationToken)
    {
        ErrorMessage = null;
        StatusText = string.Empty;
        try
        {
            var csv = ReportService.BuildCsv(_records);
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
            var result = await FileSaver.Default.SaveAsync($"apexpost-intake-{Day:yyyy-MM-dd}.csv", stream, cancellationToken);
            if (result.IsSuccessful)
            {
                StatusText = $"Saved {Path.GetFileName(result.FilePath)}";
            }
            else if (result.Exception is not null)
            {
                ErrorMessage = "The report could not be saved. Choose another place and try again.";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException)
        {
            ErrorMessage = "The report could not be saved. Choose another place and try again.";
        }
    }

    [RelayCommand]
    private Task BackAsync() => Navigator.GoToAsync("..");
}
