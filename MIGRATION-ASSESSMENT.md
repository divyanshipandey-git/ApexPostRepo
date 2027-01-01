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
| 4 | `Color.FromHex` | `App.xaml.cs`: 1, `Delivery.cs`: 1, `DeliveryDetailsPage.xaml.cs`: 1 | `Color.FromArgb` | Upgrade Assistant (it did this one) |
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

## Part E: Upgrade Assistant and manual conversion

The converted copies are: the Upgrade Assistant result on branch `week10-ua-automated` (folder `automated/`), and the hand-written
single project `src/ApexPost.Courier` on the main Week 10 branch.

### E-1 Running the tool

`upgrade-assistant` 1.0.518 was installed with `dotnet tool install -g upgrade-assistant`. On branch `week10-ua-automated` the
legacy solution was copied to `automated/ApexPost.Courier.Automated/` (one commit), then the tool was run on it and its output was
committed unchanged as a second commit, together with the console output in `docs/week10/upgrade-assistant-log.txt`.

* The tool refused the `.sln` ("Project path is invalid"), so it was run once per project.
* `ApexPost.Courier` (shared library): **succeeded** (16 steps succeeded, 0 failed, 6 skipped).
* `ApexPost.Courier.Android` (classic Xamarin.Android project): **failed** to load; the stack trace is kept at the end of the log.
  It is left untouched in the automated copy.

### E-2 What the tool changed

`git diff --stat` over the copy: 12 files changed, 70 insertions, 30 deletions (the tool's whole output is one commit).

| Area | Change |
|---|---|
| Project format | stays SDK-style; `netstandard2.0` became a MAUI class library with `UseMaui` and `SingleProject` |
| Target frameworks | `net8.0-ios;net8.0-android;net8.0` plus `net8.0-windows10.0.19041.0` on Windows (not `net10.0`: this version of the tool stops at net8.0) |
| Packages removed | `Xamarin.Forms`, `Xamarin.Essentials`, `Xamarin.CommunityToolkit` |
| Packages added | `Microsoft.Maui.Controls` (`$(MauiVersion)`), `Microsoft.Maui.Controls.Compatibility`, `CommunityToolkit.Maui` 5.3.0; `Newtonsoft.Json` raised to 13.0.4 |
| XAML namespaces | `http://xamarin.com/schemas/2014/forms` changed to `http://schemas.microsoft.com/dotnet/2021/maui` in all 3 files; the `xct` namespace changed to the CommunityToolkit.Maui one |
| C# namespaces | `using Xamarin.Forms;` replaced by `Microsoft.Maui`, `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Compatibility`, `Microsoft.Maui.Graphics`; `Xamarin.Forms.Xaml` by `Microsoft.Maui.Controls.Xaml` |
| Code | `Color.FromHex` to `Color.FromArgb` (3 places), `Color.White` to `Colors.White`; `// TODO` comments on `Device.StartTimer` and `Device.RuntimePlatform` |
| New file | `MauiProgramExtensions.cs` (a `UseSharedMauiApp` extension that refers to an `AppShell` the app does not have) |

### E-3 What it left for you

The committed result does not build. Two builds are recorded in `docs/week10/build-automated.txt`.

1. As committed (`-f net8.0-android`): restore fails with **3 errors, 0 warnings** and nothing is compiled.
   `NETSDK1202` x2 (the net8.0 iOS and Android workloads are out of support in the .NET 10 SDK) and `NU1015` x1 (`Microsoft.Maui.Controls`
   has no version because `MauiVersion` is not set outside a MAUI head project).
2. To see the code errors, a second build overrides the framework, the MAUI version and the repository-wide "warnings as errors" setting
   on the command line only (no file edited): **5 errors and 30 warnings**.

| Code | Count | Meaning |
|---|---|---|
| CS0122 | 2 | `MessagingCenter` is inaccessible: MAUI hides it; use `WeakReferenceMessenger` |
| CS0246 | 2 | `AppShell` not found: the generated `MauiProgramExtensions` assumes a Shell that the app does not have |
| CS1061 | 1 | `UseMauiCommunityToolkit` not found: the toolkit version the tool chose does not match the MAUI version |

Warnings by code: CS0618 x12 (obsolete controls and APIs such as `Frame`, `ListView`, `Device.*`, layout options), CS8618 x7,
CS8625 x2, CS8602 x2, CS8612 x1, CS8604 x1 (nullable), CS0612 x5 (obsolete without a message). With only 5 errors, the "first 20"
are all of them.

What the tool left for a person: the `RelativeLayout` (9 lines), `Frame` (3), `ListView` (2), `MessagingCenter` (2), `DependencyService.Get`
(3 plus 3 `[assembly: Dependency]`), `*AndExpand` (5), `Acr.UserDialogs` (6 lines), `Device.BeginInvokeOnMainThread` (2),
`Device.StartTimer` (2, with a TODO), `Device.RuntimePlatform` (3, with a TODO), `Application.MainPage` (2) and the whole Android head
(16 `Xamarin.` references, still a classic project).

### E-4 Manual conversion and "Automated vs manual"

`src/ApexPost.Courier` is a new single .NET 10 MAUI project (Android and Windows). The project file was written by hand.

| | Automated (`automated/.../ApexPost.Courier.csproj`) | Manual (`src/ApexPost.Courier/ApexPost.Courier.csproj`) |
|---|---|---|
| Structure | library project plus the untouched Android head | one project, `Platforms/Android` and `Platforms/Windows` |
| `TargetFrameworks` | `net8.0-ios;net8.0-android;net8.0` (+ windows) | `net10.0-android` (+ `net10.0-windows10.0.19041.0` on Windows) |
| `OutputType` | `Library` | `Exe` |
| `UseMaui` / `SingleProject` | yes / yes | yes / yes |
| `ApplicationId`, version | none (no `ApplicationId`, no `ApplicationDisplayVersion`) | `com.apexpost.courier`, `2.0` / `2` |
| `MauiIcon`, `MauiSplashScreen`, `MauiFont`, `MauiImage` | none | all four, plus `OpenSans` fonts |
| Packages | Microsoft.Maui.Controls, **Controls.Compatibility**, CommunityToolkit.Maui 5.3.0, Newtonsoft.Json, **Acr.UserDialogs** | Microsoft.Maui.Controls, CommunityToolkit.Maui 16.0.0, CommunityToolkit.Mvvm 8.4.2 |
| `SupportedOSPlatformVersion` | Android 21, iOS 11, Mac Catalyst 13.1, Tizen 6.5 | Android 24, Windows 10.0.17763 |
| Builds? | no (see E-3) | yes, Android and Windows, 0 errors and 0 warnings |

I continued with the manual project. The automated result was a useful list of what changes (namespaces, package names), but it kept
the three-project layout, left every old control in place behind `Controls.Compatibility`, kept two packages with no MAUI version,
and cannot be built without further edits.

### E-5 Namespaces and old APIs

| Old | New | Where |
|---|---|---|
| `Frame` | `Border` with `RoundRectangle` | `DeliveriesPage.xaml`, `DeliveryDetailsPage.xaml` |
| `RelativeLayout` | `Grid` with two rows | `DeliveriesPage.xaml` |
| `ListView` + `ViewCell` + pull to refresh | `RefreshView` + `CollectionView` | `DeliveriesPage.xaml` |
| `Device.BeginInvokeOnMainThread` | `MainThread.BeginInvokeOnMainThread` (and plain code that already runs on the UI thread) | `DeliveriesViewModel.cs` |
| `Device.StartTimer` | `IDispatcher.CreateTimer()` (`IDispatcherTimer`), started and stopped by the page | `DeliveriesViewModel.cs` |
| `Device.RuntimePlatform` | `DeviceInfo.Current.Platform == DevicePlatform.Android` | `DeliveryDetailsViewModel.cs` |
| `Color.FromHex` | `Color.FromArgb` | `Delivery.cs` |
| `Application.MainPage = ...` | `CreateWindow` override | `App.xaml.cs` |
| `*AndExpand` | removed; a `Grid` row that takes the rest of the space | both pages |
| `Acr.UserDialogs` | `Shell.Current.DisplayAlertAsync` | `DeliveryDetailsViewModel.cs` |
| `Newtonsoft.Json` | `System.Text.Json` | `DeliveryRepository.cs`, `Delivery.cs` |

Check, run from the repository root after the conversion:

```
git grep -n "Xamarin\." -- src
(no output)
git grep -n "DependencyService\|MessagingCenter\|Device\.\|Color.FromHex\|RelativeLayout\|<Frame\|<ListView\|MainPage" -- src/ApexPost.Courier
(no output)
```

All three XAML files in `src/ApexPost.Courier` use `http://schemas.microsoft.com/dotnet/2021/maui`. The Android build of the migrated
app (`docs/week10/build-final.txt`) succeeds with 0 errors and 0 warnings and the project has no Xamarin package.

## Part F: DependencyService replaced by dependency injection

**F-1.** `git grep -n "DependencyService\|\[assembly: Dependency" -- src` returns nothing.

**F-2.** The three interfaces stay (`IToastService`, `IDeviceInfoService`, `IFileShareService`) and are registered in `MauiProgram`.
`ToastService` uses the CommunityToolkit.Maui toast, `FileShareService` uses `Share.Default.RequestAsync`, and `DeviceInfoService`
wraps `DeviceInfo`; its platform-specific line is a partial method implemented in `Platforms/Android/DeviceInfoService.Android.cs`
and `Platforms/Windows/DeviceInfoService.Windows.cs`.

**F-3.** View models and pages take what they need in their constructors. `Shell` builds the pages from the service provider
(`ContentTemplate="{DataTemplate views:DeliveriesPage}"` for the first page and `Routing.RegisterRoute` for the details page).
There is no `new SomeViewModel()` in code-behind and no `IPlatformApplication.Current.Services` lookup. Shell's own static
(`Shell.Current`) is used for navigation and for the confirmation dialog.

**F-4.** Lifetimes and the messenger replacement are in `WEEK10-DESIGN.md`. `MessagingCenter` became `WeakReferenceMessenger`;
`DeliveriesViewModel` registers in `Start()` when the page appears and calls `UnregisterAll` in `Stop()` when it goes away.
