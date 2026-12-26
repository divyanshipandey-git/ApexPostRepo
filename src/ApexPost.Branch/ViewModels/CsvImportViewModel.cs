using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>One line of the file on screen: what it says, whether it can be imported, and what happened to it.</summary>
public sealed partial class CsvRowItem : ObservableObject
{
    public CsvRowItem(CsvCheckedRow row)
    {
        Record = row.Record;
        State = row.State;
        Reason = row.Reason;
    }

    public CsvRecord Record { get; }

    public int LineNumber => Record.LineNumber;

    public string TrackingNumber => string.IsNullOrEmpty(Record.TrackingNumber) ? "(no tracking number)" : Record.TrackingNumber;

    public string Summary => $"Line {LineNumber}: {Record.RecipientName}, {Record.RecipientCity}";

    [ObservableProperty]
    private CsvRowState _state;

    [ObservableProperty]
    private string _reason = string.Empty;
}

public sealed class CsvRowGroup : ObservableCollection<CsvRowItem>
{
    public CsvRowGroup(string name) => Name = name;

    public string Name { get; }
}

/// <summary>Import shipments from a CSV file: pick, check every row, preview, then create the valid rows through the API.</summary>
public sealed partial class CsvImportViewModel : ViewModelBase
{
    private const long MaxFileBytes = 512 * 1024;

    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private readonly CsvRowGroup _valid = new("Ready to import");
    private readonly CsvRowGroup _invalid = new("Cannot be imported");

    [ObservableProperty]
    private string _fileName = "No file chosen";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private int _validCount;

    [ObservableProperty]
    private int _invalidCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress))]
    private int _doneCount;

    [ObservableProperty]
    private int _createdCount;

    [ObservableProperty]
    private int _rejectedCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand), nameof(PickFileCommand))]
    private bool _isImporting;

    [ObservableProperty]
    private string _resultText = string.Empty;

    public CsvImportViewModel(IShipmentDataService data, ShipmentChangeNotifier changes)
    {
        _data = data;
        _changes = changes;
        Groups = [_valid, _invalid];
    }

    public ObservableCollection<CsvRowGroup> Groups { get; }

    public double Progress => ValidCount == 0 ? 0 : (double)DoneCount / ValidCount;

    partial void OnValidCountChanged(int value) => OnPropertyChanged(nameof(Progress));

    private static FilePickerFileType CsvTypes => new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.Android] = ["text/csv", "text/comma-separated-values", "application/csv", "text/plain"],
        [DevicePlatform.WinUI] = [".csv"],
        [DevicePlatform.iOS] = ["public.comma-separated-values-text"],
        [DevicePlatform.MacCatalyst] = ["public.comma-separated-values-text"],
    });

    private bool CanPick() => !IsImporting;

    [RelayCommand(CanExecute = nameof(CanPick), AllowConcurrentExecutions = false)]
    private async Task PickFileAsync()
    {
        ErrorMessage = null;
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose a shipments CSV file", FileTypes = CsvTypes });
            if (file is null)
            {
                return;
            }

            string text;
            await using (var stream = await file.OpenReadAsync())
            {
                if (stream.CanSeek && stream.Length > MaxFileBytes)
                {
                    ErrorMessage = $"The file is larger than {MaxFileBytes / 1024} KB, which is too big for one import.";
                    return;
                }

                using var reader = new StreamReader(stream);
                text = await reader.ReadToEndAsync();
            }

            FileName = file.FileName;
            Load(text);
        }
        catch (Exception ex) when (ex is PermissionException or IOException or UnauthorizedAccessException or FeatureNotSupportedException)
        {
            ErrorMessage = "The file could not be opened. Check that the app is allowed to read it.";
        }
    }

    private void Load(string text)
    {
        _valid.Clear();
        _invalid.Clear();
        ResultText = string.Empty;
        DoneCount = CreatedCount = RejectedCount = 0;

        var (rows, problem) = CsvShipmentReader.Read(text);
        if (problem is not null)
        {
            ErrorMessage = problem;
            ValidCount = InvalidCount = 0;
            return;
        }

        foreach (var row in rows)
        {
            (row.State == CsvRowState.Valid ? _valid : _invalid).Add(new CsvRowItem(row));
        }

        ValidCount = _valid.Count;
        InvalidCount = _invalid.Count;
    }

    private bool CanImport() => ValidCount > 0 && !IsImporting;

    [RelayCommand(CanExecute = nameof(CanImport), IncludeCancelCommand = true)]
    private async Task ImportAsync(CancellationToken cancellationToken)
    {
        IsImporting = true;
        ErrorMessage = null;
        DoneCount = CreatedCount = RejectedCount = 0;
        foreach (var row in _valid)
        {
            row.State = CsvRowState.Valid;
            row.Reason = "Ready to import";
        }

        try
        {
            foreach (var row in _valid.ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                row.State = CsvRowState.Importing;
                row.Reason = "Creating...";
                try
                {
                    await _data.CreateShipmentAsync(CsvShipmentReader.ToDraft(row.Record), cancellationToken);
                    row.State = CsvRowState.Imported;
                    row.Reason = "Created";
                    CreatedCount++;
                }
                catch (OperationCanceledException)
                {
                    row.State = CsvRowState.Skipped;
                    row.Reason = "Skipped (cancelled)";
                    throw;
                }
                catch (Exception ex)
                {
                    var problem = ApiErrorMapper.From(ex);
                    row.State = CsvRowState.Failed;
                    row.Reason = DescribeFailure(problem);
                    RejectedCount++;
                    if (problem.Kind is ApiErrorKind.Unauthorized or ApiErrorKind.Network or ApiErrorKind.TooManyRequests)
                    {
                        ErrorMessage = problem.UserMessage;
                        break;
                    }
                }

                DoneCount++;
            }
        }
        catch (OperationCanceledException)
        {
            foreach (var row in _valid.Where(r => r.State is CsvRowState.Valid or CsvRowState.Importing))
            {
                row.State = CsvRowState.Skipped;
                row.Reason = "Skipped (cancelled)";
            }
        }
        finally
        {
            IsImporting = false;
            ResultText = $"{CreatedCount} created, {RejectedCount} rejected by the server, {_valid.Count(r => r.State == CsvRowState.Skipped)} skipped, {InvalidCount} not valid in the file.";
            await _changes.RaiseChangedAsync();
        }
    }

    private static string DescribeFailure(ApiProblemException problem) => problem.Kind switch
    {
        ApiErrorKind.Conflict => "409: a shipment with this tracking number already exists.",
        ApiErrorKind.Validation when problem.FieldErrors.Count > 0 =>
            "400: " + string.Join(" ", problem.FieldErrors.SelectMany(pair => pair.Value.Select(message => $"{pair.Key}: {message}"))),
        _ => $"{problem.StatusCode}: {problem.UserMessage}",
    };

    [RelayCommand]
    private Task BackAsync() => Navigator.GoToAsync("..");
}
