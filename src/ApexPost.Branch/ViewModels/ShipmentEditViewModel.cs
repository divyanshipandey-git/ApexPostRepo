using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.Validation;

namespace ApexPost.Branch.ViewModels;

public sealed record StatusOption(ShipmentStatus Status, string Text)
{
    // A Picker shows ToString() of each item.
    public override string ToString() => Text;
}

/// <summary>
/// The create / edit form. The same ViewModel serves the "New shipment" flyout page and the pushed shipment-edit page.
/// Query parameters decide what it does:
/// <c>shipment-edit?trackingNumber=APX-12345678</c> edits that shipment (loaded from the API);
/// <c>shipment-edit?mode=create&amp;trackingNumber=APX-12345678</c> opens an empty form with the tracking number pre-filled.
/// The API validates every field; its 400 messages are shown next to the matching box.
/// </summary>
public sealed partial class ShipmentEditViewModel : ViewModelBase, IQueryAttributable
{
    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private ShipmentStatus _originalStatus = ShipmentStatus.Created;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditMode), nameof(IsCreateMode), nameof(Title))]
    private string? _editingTrackingNumber;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _trackingNumber = string.Empty;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _weight = string.Empty;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _recipientName = string.Empty;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _recipientPhone = string.Empty;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _recipientAddress = string.Empty;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _recipientCity = string.Empty;

    [ObservableProperty]
    private string _recipientPostalCode = string.Empty;

    [ObservableProperty]
    private string _country = "US";

    [ObservableProperty]
    private string _specialInstructions = string.Empty;

    [ObservableProperty]
    private string _declaredValue = string.Empty;

    [ObservableProperty]
    private StatusOption _selectedStatus;

    [ObservableProperty]
    private string? _selectedBranch;

    [ObservableProperty]
    private string _trackingNumberError = string.Empty;

    [ObservableProperty]
    private string _weightError = string.Empty;

    [ObservableProperty]
    private string _recipientNameError = string.Empty;

    [ObservableProperty]
    private string _recipientPhoneError = string.Empty;

    [ObservableProperty]
    private string _recipientAddressError = string.Empty;

    [ObservableProperty]
    private string _recipientCityError = string.Empty;

    [ObservableProperty]
    private string _recipientPostalCodeError = string.Empty;

    [ObservableProperty]
    private string _countryError = string.Empty;

    [ObservableProperty]
    private string _specialInstructionsError = string.Empty;

    [ObservableProperty]
    private string _declaredValueError = string.Empty;

    public ShipmentEditViewModel(IShipmentDataService data, ShipmentChangeNotifier changes)
    {
        _data = data;
        _changes = changes;
        StatusOptions = Enum.GetValues<ShipmentStatus>().Select(s => new StatusOption(s, ShipmentStatusText.For(s))).ToList();
        _selectedStatus = StatusOptions.First(option => option.Status == ShipmentStatus.Created);
    }

    public bool IsEditMode => EditingTrackingNumber is not null;

    public bool IsCreateMode => !IsEditMode;

    public string Title => IsEditMode ? $"Edit {EditingTrackingNumber}" : "New shipment";

    public IReadOnlyList<string> Countries { get; } = ["US", "CA", "GB", "DE", "FR", "IN"];

    // The API has no branch field. The chosen branch fills the City box and is also kept as a tag in the special instructions
    // (see BranchTag), so it is stored and shown again on the details page. The City box stays the value the API validates
    // as the delivery city, and the API remains the source of truth.
    public IReadOnlyList<string> BranchOptions { get; } = ["Bath", "Derby", "Leeds", "York", "Cardiff", "Oxford"];

    public IReadOnlyList<StatusOption> StatusOptions { get; }

    private ShipmentStatus Status => SelectedStatus.Status;

    partial void OnSelectedBranchChanged(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            RecipientCity = value;
        }
    }

    partial void OnSelectedStatusChanged(StatusOption value)
    {
        // A Picker sets null when its list is cleared; keep the last real choice.
        if (value is null)
        {
            SelectedStatus = StatusOptions.First(option => option.Status == _originalStatus);
        }
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var trackingNumber = query.TryGetValue(QueryKeys.TrackingNumber, out var value) ? value as string : null;
        var mode = query.TryGetValue(QueryKeys.Mode, out var modeValue) ? modeValue as string : null;

        if (string.IsNullOrWhiteSpace(trackingNumber))
        {
            return;
        }

        if (string.Equals(mode, "create", StringComparison.OrdinalIgnoreCase))
        {
            ResetForm();
            TrackingNumber = trackingNumber.Trim();
            return;
        }

        _ = LoadForEditAsync(trackingNumber);
    }

    protected override void OnBusyChanged() => SaveCommand.NotifyCanExecuteChanged();

    private Task LoadForEditAsync(string trackingNumber) => RunAsync(async () =>
    {
        var existing = await _data.GetShipmentAsync(trackingNumber);
        EditingTrackingNumber = existing.TrackingNumber;
        _originalStatus = existing.Status;
        TrackingNumber = existing.TrackingNumber;
        Weight = existing.WeightKg.ToString("0.##", CultureInfo.InvariantCulture);
        RecipientName = existing.RecipientName;
        RecipientPhone = existing.RecipientPhone;
        RecipientAddress = existing.RecipientAddress;
        RecipientCity = existing.RecipientCity;
        RecipientPostalCode = existing.RecipientPostalCode ?? string.Empty;
        Country = existing.RecipientCountry;
        var (branch, instructions) = BranchTag.Parse(existing.SpecialInstructions);
        SelectedBranch = branch;
        RecipientCity = existing.RecipientCity;
        SpecialInstructions = instructions;
        DeclaredValue = existing.DeclaredValue?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
        SelectedStatus = StatusOptions.First(option => option.Status == existing.Status);
    });

    // The form rules live in ShipmentFormValidator: required boxes filled here, numbers readable in TryBuildDraft.
    // The API decides whether the values are acceptable.
    private bool CanSave() =>
        !IsBusy
        && ShipmentFormValidator.IsComplete(IsEditMode, TrackingNumber, Weight, RecipientName, RecipientPhone, RecipientAddress, RecipientCity);

    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
    private async Task SaveAsync()
    {
        ClearFieldErrors();
        if (!TryBuildDraft(out var draft))
        {
            return;
        }

        if (IsEditMode)
        {
            await SaveEditAsync(draft);
        }
        else
        {
            await RunAsync(async () =>
            {
                await _data.CreateShipmentAsync(draft);
                await _changes.RaiseChangedAsync();
                await Navigator.GoToAsync(Routes.Absolute(Routes.Shipments));
                ResetForm();
            });
        }
    }

    private async Task SaveEditAsync(ShipmentDraft draft)
    {
        var statusChanged = Status != _originalStatus;
        var detailsSaved = false;

        await RunAsync(async () =>
        {
            await _data.UpdateShipmentAsync(EditingTrackingNumber!, draft);
            detailsSaved = true;
            if (statusChanged)
            {
                await _data.UpdateStatusAsync(EditingTrackingNumber!, Status);
            }

            await _changes.RaiseChangedAsync();
            await Navigator.GoToAsync("..");
        });

        // The details were saved but the status call was refused (the API allows it for couriers only): say so.
        if (detailsSaved && HasError)
        {
            ErrorMessage = $"Details saved, but the status was not changed. {ErrorMessage}";
            await _changes.RaiseChangedAsync();
        }
    }

    [RelayCommand]
    private Task CancelAsync() => IsEditMode ? Navigator.GoToAsync("..") : Navigator.GoToAsync(Routes.Absolute(Routes.Shipments));

    protected override void HandleProblem(ApiProblemException problem)
    {
        base.HandleProblem(problem);
        if (problem.Kind == ApiErrorKind.Validation)
        {
            ShowFieldErrors(problem.FieldErrors);
        }
    }

    private bool TryBuildDraft(out ShipmentDraft draft)
    {
        draft = new ShipmentDraft();

        var check = ShipmentFormValidator.Check(Weight, DeclaredValue);
        if (!check.IsValid)
        {
            WeightError = check.WeightError;
            DeclaredValueError = check.DeclaredValueError;
            ErrorMessage = ShipmentFormValidator.SummaryMessage;
            return false;
        }

        draft = new ShipmentDraft
        {
            TrackingNumber = TrackingNumber.Trim(),
            WeightKg = check.Weight,
            RecipientName = RecipientName,
            RecipientPhone = RecipientPhone.Trim(),
            RecipientAddress = RecipientAddress,
            RecipientCity = RecipientCity,
            RecipientPostalCode = RecipientPostalCode,
            RecipientCountry = Country,
            SpecialInstructions = BranchTag.Compose(SelectedBranch, SpecialInstructions),
            DeclaredValue = check.DeclaredValue,
        };
        return true;
    }

    private void ShowFieldErrors(IReadOnlyDictionary<string, string[]> errors)
    {
        var other = new List<string>();
        foreach (var (key, messages) in errors)
        {
            var text = string.Join(" ", messages);
            switch (NormalizeKey(key))
            {
                case "trackingnumber": TrackingNumberError = text; break;
                case "weightkg": WeightError = text; break;
                case "recipientname": RecipientNameError = text; break;
                case "recipientphone": RecipientPhoneError = text; break;
                case "recipientaddress": RecipientAddressError = text; break;
                case "recipientcity": RecipientCityError = text; break;
                case "recipientpostalcode": RecipientPostalCodeError = text; break;
                case "recipientcountry": CountryError = text; break;
                case "specialinstructions": SpecialInstructionsError = text; break;
                case "declaredvalue": DeclaredValueError = text; break;
                default: other.Add(text); break;
            }
        }

        if (other.Count > 0)
        {
            ErrorMessage = $"{ErrorMessage} {string.Join(" ", other)}".Trim();
        }
    }

    // The API may send "WeightKg", "weightKg" or "request.WeightKg": compare the last part, ignoring case.
    private static string NormalizeKey(string key)
    {
        var index = key.LastIndexOf('.');
        return (index >= 0 ? key[(index + 1)..] : key).ToLowerInvariant();
    }

    private void ClearFieldErrors()
    {
        ClearError();
        TrackingNumberError = WeightError = RecipientNameError = RecipientPhoneError = RecipientAddressError = string.Empty;
        RecipientCityError = RecipientPostalCodeError = CountryError = SpecialInstructionsError = DeclaredValueError = string.Empty;
    }

    private void ResetForm()
    {
        EditingTrackingNumber = null;
        TrackingNumber = Weight = RecipientName = RecipientPhone = RecipientAddress = string.Empty;
        RecipientCity = RecipientPostalCode = SpecialInstructions = DeclaredValue = string.Empty;
        Country = "US";
        SelectedBranch = null;
        SelectedStatus = StatusOptions.First(option => option.Status == ShipmentStatus.Created);
        ClearFieldErrors();
    }
}
