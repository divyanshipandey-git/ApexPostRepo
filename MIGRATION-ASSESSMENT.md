# Migration assessment: ApexPost Courier (Xamarin.Forms 5 to .NET MAUI 10)

This file was started before any code was changed. Sections D-1 to D-4 describe the legacy app as it is in `legacy/`; the later
sections (Part E and F) are added as the conversion is done.

**Why migrate.** Microsoft ended support for every Xamarin SDK on 1 May 2024, and Google Play now asks for a newer Android target than
Xamarin.Android can build. The app cannot be updated until it runs on .NET MAUI.

**How it was assessed.** The legacy app cannot be built here: Visual Studio 2026 and the .NET 10 SDK no longer have the Xamarin
workloads. Everything below comes from reading the code and project files with `git grep` (commands are given next to each number).
The legacy source is the copy in `legacy/`; the app has one feature, *Today's deliveries* (list and details), and its six deliveries come
from an embedded JSON file, so there is no API and no sign-in.

## D-1 Inventory

| Project | Project format | Target framework | Role |
|---|---|---|---|
| `legacy/ApexPost.Courier/ApexPost.Courier.csproj` | SDK-style | `netstandard2.0` | shared UI, view models, data |
| `legacy/ApexPost.Courier.Android/ApexPost.Courier.Android.csproj` | classic (non-SDK, `Xamarin.Android.CSharp.targets`) | `MonoAndroid` 11.0 (`v11.0`) | Android head and the three platform services |

| What | Count | Command |
|---|---|---|
| XAML pages (`ContentPage`) | 2 (`DeliveriesPage`, `DeliveryDetailsPage`) | `git grep -l "ContentPage" -- 'legacy/*.xaml'` |
| View models | 2 real ones (`DeliveriesViewModel`, `DeliveryDetailsViewModel`) plus the `BaseViewModel` base class | `ls legacy/ApexPost.Courier/ViewModels` |
| `DependencyService.Get` calls | 3 (all in `DeliveryDetailsViewModel.cs`) | `git grep -c "DependencyService.Get" -- legacy` |
| `[assembly: Dependency(...)]` registrations | 3 (one per Android service file) | `git grep -c "Xamarin.Forms.Dependency(" -- legacy` |
| `MessagingCenter` calls | 2 (one `Subscribe`, one `Send`) | `git grep -c "MessagingCenter\." -- legacy` |
| Lines that mention `Xamarin.` | 26 | `git grep -n "Xamarin\." -- legacy \| wc -l` |

## D-2 Dependency audit

| Package | Version in the legacy app | Status in .NET MAUI | Risk | Reason |
|---|---|---|---|---|
| Xamarin.Forms | 5.0.0.2622 | Replaced by `Microsoft.Maui.Controls`, which comes with `UseMaui` in the project file | High | Every page, view model and XAML file uses it; the XAML namespace and many controls change. |
| Xamarin.Essentials | 1.7.0 | Built in (`Microsoft.Maui.Essentials`): `Preferences`, `Platform.Init`, `Connectivity` keep their names; namespace `Microsoft.Maui.Storage` etc. | Low | Only `Preferences` and `Platform.Init` are used. |
| Xamarin.CommunityToolkit | 2.0.2 | Replaced by `CommunityToolkit.Maui` (latest 10.x for .NET 10) | Medium | The project references it and the list page declares its `xct` namespace, but no control from it is used, so it can be removed; the toast is taken from `CommunityToolkit.Maui` instead. |
| Newtonsoft.Json | 13.0.1 | Still works, but `System.Text.Json` is built in and removes a package | Low | One `DeserializeObject` call and four `[JsonProperty]` attributes; replaced with `System.Text.Json` (decision D7). |
| Acr.UserDialogs | 7.2.0.564 | No .NET MAUI version; replaced by `Page.DisplayAlert` (or `Shell.Current.DisplayAlertAsync`) | Medium | One `ConfirmAsync` call and `UserDialogs.Init`; `DisplayAlert` does the same without a package. |

## D-3 Breaking changes found in this code

| # | Old API or pattern | Where (file: number of lines) | .NET MAUI replacement | Who changes it |
|---|---|---|---|---|
| 1 | `Device.BeginInvokeOnMainThread` | `DeliveriesViewModel.cs`: 2 | `MainThread.BeginInvokeOnMainThread` (or `IDispatcher`) | Upgrade Assistant may rename it; check by hand |
| 2 | `Device.StartTimer` | `DeliveriesViewModel.cs`: 1 | `IDispatcherTimer` from `Dispatcher.CreateTimer()` | Manual |
| 3 | `Device.RuntimePlatform` / `Device.Android` | `DeliveryDetailsPage.xaml.cs`: 2 | `DeviceInfo.Platform == DevicePlatform.Android` | Manual |
| 4 | `Color.FromHex` | `App.xaml.cs`: 1, `Delivery.cs`: 1, `DeliveryDetailsPage.xaml.cs`: 1 | `Color.FromArgb` | Manual (the tool does not know the rename) |
| 5 | `RelativeLayout` with constraint expressions | `DeliveriesPage.xaml`: 9 | `Grid` with two rows | Manual |
| 6 | `Frame` | `DeliveriesPage.xaml`: 2, `DeliveryDetailsPage.xaml`: 1 | `Border` with a `RoundRectangle` stroke shape | Manual |
| 7 | `ListView` with `ViewCell` and pull to refresh | `DeliveriesPage.xaml`: 2 | `CollectionView` inside a `RefreshView` | Manual |
| 8 | `Application.MainPage` (set and assigned) | `App.xaml.cs`: 2 | `CreateWindow` override returning `new Window(...)` | Manual |
| 9 | `MessagingCenter.Subscribe` / `Send` | `DeliveriesViewModel.cs`: 1, `DeliveryDetailsViewModel.cs`: 1 | `WeakReferenceMessenger` from CommunityToolkit.Mvvm with a message class | Manual |
| 10 | `*AndExpand` layout options (`FillAndExpand`, `CenterAndExpand`, `EndAndExpand`) | `DeliveriesPage.xaml`: 2, `DeliveryDetailsPage.xaml`: 3 | Plain `Fill`, `Center`, `End`, with a `Grid` row that takes the leftover space | Manual (the tool does not change layout) |
| 11 | `DependencyService.Get` / `[assembly: Dependency]` | `DeliveryDetailsViewModel.cs`: 3, Android services: 3 | Constructor injection with services registered in `MauiProgram` | Manual |
| 12 | `FormsAppCompatActivity` with `Forms.Init` | `MainActivity.cs`: 1 | `MauiAppCompatActivity` with `MauiProgram.CreateMauiApp()` | Tool converts the Android head, but not into a single project |
| 13 | XAML namespace `http://xamarin.com/schemas/2014/forms` | 3 XAML files (App.xaml and 2 pages) | `http://schemas.microsoft.com/dotnet/2021/maui` | Upgrade Assistant should do it |
| 14 | `using Xamarin.Forms;`, `Xamarin.Forms.Xaml`, `Xamarin.Essentials` | 8 C# files (`git grep -l "using Xamarin" -- legacy`) | `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Xaml`, `Microsoft.Maui.*` | Upgrade Assistant should do it |
| 15 | `Acr.UserDialogs` (`UserDialogs.Init`, `ConfirmAsync`) | `MainActivity.cs`: 2, `DeliveryDetailsViewModel.cs`: 2 | `DisplayAlert` | Manual |
| 16 | `Xamarin.Android` project format and references | `ApexPost.Courier.Android.csproj` | Single SDK-style project with `net10.0-android` | Tool produces an SDK-style Android project; single project is manual |

## D-4 Framework mapping

| Xamarin.Forms | .NET MAUI |
|---|---|
| XAML namespace `http://xamarin.com/schemas/2014/forms` | `http://schemas.microsoft.com/dotnet/2021/maui` |
| `x:` namespace `http://schemas.microsoft.com/winfx/2009/xaml` | unchanged |
| `using Xamarin.Forms;` | `using Microsoft.Maui.Controls;` (plus `Microsoft.Maui` and `Microsoft.Maui.Graphics` for `Color`) |
| `using Xamarin.Forms.Xaml;` | `using Microsoft.Maui.Controls.Xaml;` |
| `using Xamarin.Essentials;` | `using Microsoft.Maui.Devices; Microsoft.Maui.Storage; Microsoft.Maui.ApplicationModel;` (by feature) |
| `DependencyService.Get<T>()` | constructor injection; `builder.Services.AddSingleton<IT, T>()` in `MauiProgram` |
| `MessagingCenter.Send / Subscribe` | `WeakReferenceMessenger.Default.Send / Register` (CommunityToolkit.Mvvm), `Unregister` when finished |
| `Application.MainPage = page` | `protected override Window CreateWindow(IActivationState? state) => new Window(page)` |
| `Device.*` | `MainThread`, `IDispatcher`, `DeviceInfo`, `DevicePlatform` |
| Three projects: shared .NET Standard library, Android head (and an iOS head) | One SDK-style project with `<TargetFrameworks>`, platform code under `Platforms/<platform>` |
| `FormsAppCompatActivity`, `Forms.Init` | `MauiAppCompatActivity`, `MauiProgram.CreateMauiApp` |
| `[assembly: Dependency]` services in the head project | partial classes in `Platforms/` or `#if` blocks, registered in `MauiProgram` |
