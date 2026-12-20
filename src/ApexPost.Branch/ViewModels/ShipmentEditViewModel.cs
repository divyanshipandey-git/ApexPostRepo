using System.Globalization;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>One entry of the status Picker.</summary>
public sealed record StatusOption(ShipmentStatus Status, string Text);

/// <summary>
/// The create / edit form. Simple checks (required fields filled, numbers readable) decide whether Save is enabled;
/// the API stays the judge, and its 400 messages are shown next to the matching field.
/// </summary>
public sealed class ShipmentEditViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private readonly string? _editingTrackingNumber;
    private readonly ShipmentStatus _originalStatus;

    private string _trackingNumber = string.Empty;
    private string _weight = string.Empty;
    private string _recipientName = string.Empty;
    private string _recipientPhone = string.Empty;
    private string _recipientAddress = string.Empty;
    private string _recipientCity = string.Empty;
    private string _recipientPostalCode = string.Empty;
    private string _country = "US";
    private string _specialInstructions = string.Empty;
    private string _declaredValue = string.Empty;
    private StatusOption _selectedStatus;

    private string _trackingNumberError = string.Empty;
    private string _weightError = string.Empty;
    private string _recipientNameError = string.Empty;
    private string _recipientPhoneError = string.Empty;
    private string _recipientAddressError = string.Empty;
    private string _recipientCityError = string.Empty;
    private string _recipientPostalCodeError = string.Empty;
    private string _countryError = string.Empty;
    private string _specialInstructionsError = string.Empty;
    private string _declaredValueError = string.Empty;

    private ShipmentEditViewModel(IShipmentDataService data, ShipmentChangeNotifier changes, Shipment? existing)
    {
        _data = data;
        _changes = changes;

        if (existing is not null)
        {
            _editingTrackingNumber = existing.TrackingNumber;
            _originalStatus = existing.Status;
            _trackingNumber = existing.TrackingNumber;
            _weight = existing.WeightKg.ToString("0.##", CultureInfo.InvariantCulture);
            _recipientName = existing.RecipientName;
            _recipientPhone = existing.RecipientPhone;
            _recipientAddress = existing.RecipientAddress;
            _recipientCity = existing.RecipientCity;
            _recipientPostalCode = existing.RecipientPostalCode ?? string.Empty;
            _country = existing.RecipientCountry;
            (_selectedBranch, _specialInstructions) = BranchTag.Parse(existing.SpecialInstructions);
            _declaredValue = existing.DeclaredValue?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
        }

        StatusOptions = Enum.GetValues<ShipmentStatus>().Select(s => new StatusOption(s, ShipmentStatusText.For(s))).ToList();
        _selectedStatus = StatusOptions.First(option => option.Status == (existing?.Status ?? ShipmentStatus.Created));

        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        CancelCommand = new AsyncRelayCommand(CancelAsync);
    }

    /// <summary>The "New shipment" screen.</summary>
    public static ShipmentEditViewModel ForCreate(IShipmentDataService data, ShipmentChangeNotifier changes) =>
        new(data, changes, existing: null);

    /// <summary>The "Edit shipment" screen, pushed from the details page.</summary>
    public static ShipmentEditViewModel ForEdit(IShipmentDataService data, Shipment shipment, ShipmentChangeNotifier changes) =>
        new(data, changes, shipment);

    public bool IsEditMode => _editingTrackingNumber is not null;

    public bool IsCreateMode => !IsEditMode;

    public string Title => IsEditMode ? $"Edit {_editingTrackingNumber}" : "New shipment";

    /// <summary>Pickers: the countries the form offers and the statuses a shipment can have.</summary>
    public IReadOnlyList<string> Countries { get; } = ["US", "CA", "GB", "DE", "FR", "IN"];

    // The API has no branch field. The chosen branch fills the City box and is also kept as a tag in the special instructions
    // (see BranchTag), so it is stored and shown again on the details page. The City box stays the value the API validates
    // as the delivery city, and the API remains the source of truth.
    public IReadOnlyList<string> BranchOptions { get; } = ["Bath", "Derby", "Leeds", "York", "Cardiff", "Oxford"];

    private string? _selectedBranch;
    public string? SelectedBranch
    {
        get => _selectedBranch;
        set
        {
            if (SetProperty(ref _selectedBranch, value) && !string.IsNullOrWhiteSpace(value))
            {
                RecipientCity = value;
            }
        }
    }

    public IReadOnlyList<StatusOption> StatusOptions { get; }

    // ------------------------------------------------------------------------------------------- form fields

    public string TrackingNumber { get => _trackingNumber; set => Set(ref _trackingNumber, value); }

    public string Weight { get => _weight; set => Set(ref _weight, value); }

    public string RecipientName { get => _recipientName; set => Set(ref _recipientName, value); }

    public string RecipientPhone { get => _recipientPhone; set => Set(ref _recipientPhone, value); }

    public string RecipientAddress { get => _recipientAddress; set => Set(ref _recipientAddress, value); }

    public string RecipientCity { get => _recipientCity; set => Set(ref _recipientCity, value); }

    public string RecipientPostalCode { get => _recipientPostalCode; set => Set(ref _recipientPostalCode, value); }

    public string Country { get => _country; set => Set(ref _country, value); }

    public string SpecialInstructions { get => _specialInstructions; set => Set(ref _specialInstructions, value); }

    public string DeclaredValue { get => _declaredValue; set => Set(ref _declaredValue, value); }

    public StatusOption SelectedStatus { get => _selectedStatus; set { if (value is not null) { SetProperty(ref _selectedStatus, value); } } }

    private ShipmentStatus Status => _selectedStatus.Status;

    // ------------------------------------------------------------------------------- messages next to fields

    public string TrackingNumberError { get => _trackingNumberError; private set => SetProperty(ref _trackingNumberError, value); }

    public string WeightError { get => _weightError; private set => SetProperty(ref _weightError, value); }

    public string RecipientNameError { get => _recipientNameError; private set => SetProperty(ref _recipientNameError, value); }

    public string RecipientPhoneError { get => _recipientPhoneError; private set => SetProperty(ref _recipientPhoneError, value); }

    public string RecipientAddressError { get => _recipientAddressError; private set => SetProperty(ref _recipientAddressError, value); }

    public string RecipientCityError { get => _recipientCityError; private set => SetProperty(ref _recipientCityError, value); }

    public string RecipientPostalCodeError { get => _recipientPostalCodeError; private set => SetProperty(ref _recipientPostalCodeError, value); }

    public string CountryError { get => _countryError; private set => SetProperty(ref _countryError, value); }

    public string SpecialInstructionsError { get => _specialInstructionsError; private set => SetProperty(ref _specialInstructionsError, value); }

    public string DeclaredValueError { get => _declaredValueError; private set => SetProperty(ref _declaredValueError, value); }

    public AsyncRelayCommand SaveCommand { get; }

    public AsyncRelayCommand CancelCommand { get; }

    // --------------------------------------------------------------------------------------------- behaviour

    protected override void OnBusyChanged() => SaveCommand.RaiseCanExecuteChanged();

    private void Set(ref string field, string value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (SetProperty(ref field, value, name))
        {
            SaveCommand.RaiseCanExecuteChanged();
        }
    }

    // Simple form validation: the required fields are filled. The API decides whether the values are acceptable.
    private bool CanSave() =>
        !IsBusy
        && (IsEditMode || !string.IsNullOrWhiteSpace(TrackingNumber))
        && !string.IsNullOrWhiteSpace(Weight)
        && !string.IsNullOrWhiteSpace(RecipientName)
        && !string.IsNullOrWhiteSpace(RecipientPhone)
        && !string.IsNullOrWhiteSpace(RecipientAddress)
        && !string.IsNullOrWhiteSpace(RecipientCity);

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
            await _data.UpdateShipmentAsync(_editingTrackingNumber!, draft);
            detailsSaved = true;
            if (statusChanged)
            {
                await _data.UpdateStatusAsync(_editingTrackingNumber!, Status);
            }

            await _changes.RaiseChangedAsync();
            await Navigator.PopToRootAsync();
        });

        // The details were saved but the status call was refused (the API allows it for couriers only): say so.
        if (detailsSaved && HasError)
        {
            ErrorMessage = $"Details saved, but the status was not changed. {ErrorMessage}";
            await _changes.RaiseChangedAsync();
        }
    }

    private Task CancelAsync() => IsEditMode ? Navigator.PopAsync() : Navigator.GoToAsync(Routes.Absolute(Routes.Shipments));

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
        var ok = true;

        if (!double.TryParse(Weight.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var weight))
        {
            WeightError = "Enter the weight as a number, for example 2.5.";
            ok = false;
        }

        double? declared = null;
        if (!string.IsNullOrWhiteSpace(DeclaredValue))
        {
            if (double.TryParse(DeclaredValue.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                declared = value;
            }
            else
            {
                DeclaredValueError = "Enter the value as a number, for example 120.";
                ok = false;
            }
        }

        if (!ok)
        {
            ErrorMessage = "Some values are not valid. Please check the marked fields.";
            return false;
        }

        draft = new ShipmentDraft
        {
            TrackingNumber = TrackingNumber.Trim(),
            WeightKg = weight,
            RecipientName = RecipientName,
            RecipientPhone = RecipientPhone.Trim(),
            RecipientAddress = RecipientAddress,
            RecipientCity = RecipientCity,
            RecipientPostalCode = RecipientPostalCode,
            RecipientCountry = Country,
            SpecialInstructions = BranchTag.Compose(SelectedBranch, SpecialInstructions),
            DeclaredValue = declared,
        };
        return true;
    }

    /// <summary>Puts each API message next to its field. Messages for a field the form does not have go to the banner.</summary>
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
        TrackingNumber = Weight = RecipientName = RecipientPhone = RecipientAddress = string.Empty;
        RecipientCity = RecipientPostalCode = SpecialInstructions = DeclaredValue = string.Empty;
        Country = "US";
        SelectedBranch = null;
        ClearFieldErrors();
    }
}
