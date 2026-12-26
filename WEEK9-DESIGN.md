# Week 9: Branch Operations Toolkit (design)

The Branch app (`src/ApexPost.Branch`, .NET MAUI, Android and Windows) now covers the counter work around a parcel: scanning, intake, dispatch bags, labels, CSV import, nearest branch and the end-of-day report. The API is unchanged.

Allowed packages only: `CommunityToolkit.Mvvm`, `CommunityToolkit.Maui` and one barcode library (`ZXing.Net.Maui.Controls`, see DECISIONS.md).

## 1. Route table

All routes are registered once in `Helpers/RouteRegistry.cs`; names and query keys are constants in `Helpers/Routes.cs`.

| Route | Page | Parameters | Opened from |
|---|---|---|---|
| `shipment-details` | Shipment details | `trackingNumber` | Shipment list, scanner (found) |
| `shipment-edit` | Create / edit shipment | `mode` (`create`/`edit`), `trackingNumber` | Details, scanner (not found), new-shipment button |
| `scanner` | Scanner (reused) | `purpose` = `find`, `intake` or `bag` | Bottom-bar Scan, intake, dispatch bag |
| `intake` | Counter intake | `trackingNumber` | Details, scanner |
| `dispatch-bag` | Dispatch bag | none | Dashboard |
| `bag-summary` | Bag summary | `DispatchBag` object | Dispatch bag |
| `label` | Label (QR and Code 128) | `trackingNumber` | Details |
| `csv-import` | CSV import | none | Dashboard |
| `branch-finder` | Nearest branch | none | Dashboard |
| `day-report` | End-of-day report | none | Dashboard |

Relative navigation: the scanner returns to its caller with `..`; after "not found" it replaces itself with `../shipment-edit?mode=create&trackingNumber=...`; bag summary finishes with `../..` back to the dashboard. The bottom bar has a Scan button (`scanner?purpose=find`).

## 2. Passing a complex object

The dispatch bag is handed to the summary page without being serialised into a string:

```csharp
await Shell.Current.GoToAsync(Routes.BagSummary,
    new ShellNavigationQueryParameters { [QueryKeys.Bag] = bag });
```

`BagSummaryViewModel` implements `IQueryAttributable` and reads `query[QueryKeys.Bag] as DispatchBag`. A `ShellNavigationQueryParameters` value is used once and is not kept in the URL, so it is never left behind in the navigation stack.

## 3. Returning a result from the reused scanner

The scanner is one page with three purposes. For `find` it opens the shipment (or offers to create it); for `intake` it opens intake. For `bag` the dispatch bag page has asked a question with `WeakReferenceMessenger` (`BagScanRequest`, an `AsyncRequestMessage`); the scanner answers with a `BagScanResult` and goes back with `..`, so the bag page keeps its state and decides itself whether the number is a duplicate, unknown or over the limit.

## 4. CommunityToolkit.Mvvm, before and after

`ShipmentDetailsViewModel` before (own classes in `Helpers`): a backing field plus `SetProperty` in a hand-written property, one `RelayCommand`/`AsyncRelayCommand` field per command created in the constructor, and manual `RaiseCanExecuteChanged` calls.

After: fields carry `[ObservableProperty]`, `[NotifyPropertyChangedFor]` and `[NotifyCanExecuteChangedFor]`; each command is a method with `[RelayCommand]` (`CanExecute`, `AllowConcurrentExecutions = false`, `IncludeCancelCommand` where a run can be cancelled, for example the CSV import). The own `ObservableObject`, `RelayCommand` and `AsyncRelayCommand` classes were removed. `ViewModelBase` keeps `IsBusy`, `ErrorMessage` and `CanRetry` on top of the Toolkit base.

`EventToCommandBehavior` (Toolkit) runs `LoadCommand` on the pages' `Appearing` event, so the code-behind holds no logic. A page's own `Behaviors` list does not inherit its `BindingContext`, so `PageExtensions.ShareBindingContextWithBehaviors` passes it on after it is set.

## 5. Compiled bindings, converters and behaviors

* Every page and every template has `x:DataType`. `ApexPost.Branch.csproj` turns warnings XC0022 and XC0025 into build errors, so a binding without a type fails the build.
* Two-way bindings: form fields, theme picker, bag-limit stepper, GPS accuracy picker (Settings), condition picker and notes (intake). `StringFormat` is used for weights, counts and dates.
* Own converters (`Converters/Converters.cs`): `PhotoPathToImageSourceConverter`, `CoordinatesConverter`, `DistanceConverter`, `CsvRowStateToColorConverter`, `BagCountToColorConverter`, plus the earlier status, date and dash converters.
* Toolkit converters used in XAML: `BoolToObjectConverter`, `IsStringNotNullOrEmptyConverter`, `IsNotEqualConverter`.
* Behaviors: `TrackingNumberBehavior` (upper-cases, inserts `APX-`, keeps eight digits, reports validity) and `NumericRangeBehavior` (weight and numeric fields). `FormField` chooses the behavior through its `Rule` property.

## 6. Use cases: permission flow and Windows fallback

Permissions are asked at the moment of need, through `Services/Device/PermissionService`. A refusal shows an explanation and a Retry; when Android will not ask again ("permanently denied") the message offers **Open settings** (`AppInfo.ShowSettingsUI()`). The app never crashes on refusal.

| Use case | Android | Permission flow | Windows fallback |
|---|---|---|---|
| UC1 scan to find | Camera preview, torch, overlay frame, colour flash and vibration on a read | Camera asked when the scanner opens | Typed tracking number (same page, same rules) |
| UC2 intake | Photo from the camera (`MediaPicker`), condition, notes, GPS; saved on the device in JSON plus a downsized photo, purged after 30 days | Camera when taking the photo, location when reading GPS; either can be skipped | Photo from a file; location only if the device gives it, otherwise saved without |
| UC3 dispatch bag | Scanner in `bag` mode; duplicates and unknown numbers rejected; limit from Settings | Camera, as UC1 | Typed numbers |
| UC4 label | QR and Code 128 drawn from the tracking number | none | Same |
| UC5 CSV import | `FilePicker` with CSV filters; preview grouped by Valid / Invalid; progress; Cancel; per row result from the API (400 and 409 shown per row) | none (the picker is the system dialog) | Same |
| UC6 nearest branch | Position from GPS, 10 branches from `Resources/Raw/branches.json`, sorted by distance | Location when the page opens | Same list; without a position the list is alphabetical and a message says why |
| UC7 day report | Summary, then CSV saved with the Toolkit `FileSaver` | none | Same |

Untrusted input: CSV files are capped (512 KB, 200 rows) and each cell is validated before any call; report cells that start with `=`, `+`, `-` or `@` are prefixed so a spreadsheet does not run them; photos and coordinates stay on the device and are not logged.

## 7. Theme system

`Resources/Styles` has separate dictionaries: `Colors.xaml` (palette), `Styles.xaml`, `LightTheme.xaml` and `DarkTheme.xaml`, merged in `App.xaml`. Colors that must change with the theme are `DynamicResource`; fixed sizes, spacings and corner radii are `StaticResource`. At least one `AppThemeBinding` is used where a value depends on the system theme directly. In Settings the choice **System / Light / Dark** is stored with `Preferences`; `ThemeManager` applies it at start and at once on change, and in System mode follows `RequestedThemeChanged` while the app runs.

Platform customisation: one new handler customisation (`Editor` handler in `HandlerCustomizations.cs`) and one new `OnPlatform` style value (`HintOverlayLabel` font size).

## 8. API gaps

* The API has no intake, photo or scan-in-bag endpoint, so intake records and photos are kept on the device only (and are lost if the app data is cleared).
* There is no bulk import endpoint; the import calls the existing create endpoint once per row and shows its 400/409 result per row.
* Dispatch bags are not stored by the API; a bag exists only in the app until the summary is closed.
* There is no branch endpoint; the branch list is a packaged file.
