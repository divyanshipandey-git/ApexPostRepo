# ApexPost Branch App: design (Weeks 7 and 8)

The ApexPost Branch App is a .NET MAUI app (Android and Windows) for branch staff. It lists shipments, shows one shipment with its scan history, and creates, edits and deletes shipments. Week 7 built it on in-memory sample data; Week 8 connected it to the real API by changing one line in `App.xaml.cs`.

## 1. Project structure

One MAUI project, `src/ApexPost.Branch`, in the existing solution. It references only `ApexPost.Client` (the NSwag typed client from Week 4). The target frameworks are `net10.0-android` and `net10.0-windows10.0.19041.0` (Windows is added only when building on Windows).

| Folder | What is in it |
|---|---|
| `Platforms/Android`, `Platforms/Windows` | Entry points, manifests, and the per-platform API address (`ApiAddress.Android.cs`, `ApiAddress.Windows.cs`) |
| `Resources` | App icon, splash, images, fonts (Open Sans, SIL OFL licence in `Resources/Fonts/OFL.txt`) and `Styles/` (Colors, Styles, LightTheme, DarkTheme) |
| `Models` | `Shipment`, `ScanEvent`, `ShipmentStatus`, paging and draft records |
| `Helpers` | Own MVVM code: `ObservableObject`, `RelayCommand`, `AsyncRelayCommand`; also `ThemeManager`, the markup extension `AppText`, a page-appearing behaviour, and two classes of constants read with `{x:Static}`: `Routes` (Shell route names, app name) and `AppConstants` (page size, timeout, shared font sizes) |
| `Validation` | `LoginValidator` and `ShipmentFormValidator`: the form rules and their messages, outside the ViewModels |
| `Services` | `IShipmentDataService` with `InMemoryShipmentDataService` and `ApiShipmentDataService`, `ApiClientFactory` (builds the typed client once), `SessionState`, `Navigator`, error mapping |
| `ViewModels` | One per screen (`LoginViewModel`, `DashboardViewModel`, `ShipmentListViewModel`, `ShipmentDetailsViewModel`, `ShipmentEditViewModel`, `SettingsViewModel`) plus `ShellViewModel` and `ViewModelBase` |
| `Views`, `Controls`, `Converters` | Pages and ContentViews; reusable controls; value converters |

No MVVM NuGet package is used (no CommunityToolkit.Mvvm) and there is no dependency-injection container. `App` creates the session and the data service once and passes them down through constructors.

### Platform abstraction
The API base address differs per platform, so it lives in one partial class: `ApiAddress` (shared) with `PlatformBaseAddress()` implemented in `Platforms/Android` (`http://10.0.2.2:54403/`, the emulator's name for the PC) and `Platforms/Windows` (`https://localhost:54402/`). Nothing else in the app knows the address.

### How a MAUI control becomes a native control (handlers)
A cross-platform control such as `Entry` has no drawing code. At run time MAUI creates a **handler** for it (`EntryHandler`), and the handler creates the native control: an `EditText` on Android and a `TextBox` on Windows. The handler has a **mapper**: a table from each property (`Text`, `TextColor`, ...) to code that applies it to the native view. `HandlerCustomizations.cs` adds to those mappers with `Mapper.AppendToMapping`, so my code runs after MAUI's own mapping and can reach the native view (`handler.PlatformView`) where the cross-platform API has no property.

## 2. XAML decisions

* **Hierarchy and namespaces.** Every page declares `x:Class` (its code-behind partial class), the default MAUI namespace, `xmlns:x`, and `xmlns:` prefixes for my own namespaces (`helpers`, `controls`, `converters`). `x:Name` is used where code or another element must refer to an element (for example `x:Reference Root` inside reusable controls, the Shell content hosts).
* **Property elements and attached properties.** Property-element syntax for things that are not a string (`Border.StrokeShape`, `CollectionView.EmptyView`, `Shell.FlyoutHeader`); attached properties for layout (`Grid.Row`, `AbsoluteLayout.LayoutBounds`, `BindableLayout.ItemsSource`, `Shell.BackgroundColor`).
* **XAML compilation (XamlC).** Every XAML file has `<?xaml-comp compile="true" ?>`. XamlC turns the XAML into IL at build time instead of parsing text at run time, so a wrong property name, an unknown type or a bad value is a **build error** (I met one: a `Style` BasedOn written in a form XamlC rejected), and start-up is faster.
* **Markup extensions.** `{StaticResource}` for things that never change (brand colours, explicit styles), `{DynamicResource}` for everything that changes with the theme, `{Binding}` with a converter (`StatusToColorConverter`, `LocalDateTimeConverter`, ...) or `StringFormat` (`'{0:F2} kg'` gives "2.50 kg"), `AppText` (the custom markup extension) for all wording **and for number and date formats**: `StringFormat={helpers:AppText WeightFormat}` gives "2.50 kg" on the list and on the details page, `MoneyFormat` the declared value and surcharge, `LongDateFormat` the dashboard date, all defined once in `UiText`; `{x:Static}` for the Shell route names and the app name (`Routes` class: `{x:Static helpers:Routes.Dashboard}` in the flyout, the bottom bar and the pages, so route strings cannot drift apart), `{OnPlatform}` and `{OnIdiom}` for values that differ per platform or device (font sizes, corner radius, grid columns, paddings).
* **Status colour converter.** `StatusToColorConverter` (`Converters/Converters.cs`) turns a shipment status into the badge colour. It builds the resource key `"Status" + enum name` (for example `StatusInTransit`) and looks it up in `Resources/Styles/Colors.xaml` (Created grey, Picked up blue, In transit purple, Out for delivery amber, Delivered green, Failed red). `Controls/StatusBadge.xaml` declares it as `<conv:StatusToColorConverter x:Key="StatusColor" />` and uses it as `BackgroundColor="{Binding Source={x:Reference Root}, Path=Status, Converter={StaticResource StatusColor}}"`; `StatusToTextConverter` gives the label text. The shipments list, the details header and the overview all use the same `StatusBadge`, so the colour logic lives in one place.
* **Custom markup extension.** `{helpers:AppText SignInTitle}` (`AppTextExtension`) reads screen wording from one table (`UiText`). A missing key shows as `[Key]`, so a typo is visible at once.
* **Styles.** `Resources/Styles/Styles.xaml`: implicit styles for `Label`, `Entry`, `Picker`, `Button`, `ContentPage`; explicit styles (`HeadlineLabel`, `CaptionLabel`, `ErrorLabel`, `CardBorder`, `ChipBorder`, `SecondaryButton`, `DangerButton`); `BasedOn` chains (`BaseButton` -> `SecondaryButton`, `BaseLabel` -> `HeadlineLabel` -> `StatValueLabel`).
* **Light and dark themes at run time.** `LightTheme.xaml` and `DarkTheme.xaml` (each a `ResourceDictionary` with its own code-behind class) define the same keys (`PageBackground`, `CardBackground`, `TextPrimary`, ...). Styles use `{DynamicResource}`, and `ThemeManager.Apply` swaps the dictionary and sets `Application.UserAppTheme`, so all open screens change at once. The choice is saved with `Preferences` (only a bool).

## 3. Layout choice per screen

| Screen | Layouts, and why | Phone | Desktop (Windows) |
|---|---|---|---|
| Sign in | `ScrollView` > `VerticalStackLayout`: a short form read top to bottom that must stay reachable when the keyboard covers half a phone screen. `HorizontalStackLayout` puts the button and the busy spinner side by side. | Padding `24,48,24,24`; the form uses the full width; button 160 wide. | Padding `180,72,180,24`, so the form is a centred column and not stretched over a wide window; button 180 wide. |
| Dashboard | `AbsoluteLayout` draws the floating bottom bar over the content, `ScrollView` keeps everything reachable, a `Grid` aligns the four stat cards, and a `FlexLayout` holds the four quick-action tiles because they should wrap by themselves. | Padding `16,16,16,110` (room for the bar). Stat cards in a 2x2 grid. Each tile asks for 48% of the row, so two per row. | Padding `40,24,40,120`. Stat cards in a 4x1 grid. Each tile asks for 23.5%, so four in a row; a narrower window wraps them onto more rows without any change. |
| Shipments (list) | A `Grid` with five rows (search, chips, banner or count, list `*`, pager) gives the `CollectionView` all the remaining height, so only the list scrolls and the search box and pager stay put. A `FlexLayout` holds the status chips because seven chips will not fit one phone row and must wrap. Each list row is a small `Grid` (tracking number and `StatusBadge` on the right, recipient, city and weight below). The pager is a `Grid` `Auto,*,Auto` (Previous, "Page x of y", Next) with a right margin so the floating "+" button never covers Next. `AbsoluteLayout` places the "+" button and the bar over the page. | Padding `16,12,16,96`; the bar is 94% of the width; chips wrap onto a second line. | Padding `40,16,40,100`; the bar is a fixed 460 wide, centred; the chips normally fit one line. |
| Shipment details | A `Grid` with five rows (title and badge, Overview / Scan history switch, banner, content `*`, action row) keeps the Back, Edit and Delete buttons pinned at the bottom while the content scrolls. The content host swaps `OverviewView` (`ScrollView` > `Grid` label/value table, one row per field, because every row aligns label and value in two columns) and `ScanHistoryView` (its own `CollectionView`, so it is not nested in a `ScrollView`). | Padding `16,12,16,12`; the label column is 120 wide. | Padding `40,16,40,16`; the label column is 200 wide so values line up further from the left edge. |
| New / edit shipment | `ScrollView` > `VerticalStackLayout`: a long form of one `FormField` after another, which must scroll and which has no alignment between rows. City, postal code and country share one `Grid` that changes shape with `OnIdiom`. Save and Cancel are a two-column `Grid` of equal buttons. | Padding `16,12,16,24`. City, postal code and country stack in one column, three rows, so each box is full width and easy to tap. | Padding `120,16,120,32`, a centred form. City, postal code and country sit side by side in three columns, one row, to use the width and shorten the form. |
| Settings | `AbsoluteLayout` > `ScrollView` > `VerticalStackLayout` of cards: a few independent blocks, with the bar floating over them. The theme card is a `Grid` `*,Auto` (text left, switch right). | Padding `16,16,16,110`; the bar is 94% wide. | Padding `120,24,120,120`; the cards are a centred column; the bar is 460 wide. |

## 4. Handler customisations and Android / Windows differences

Handler customisations (`HandlerCustomizations.cs`, registered in `MauiProgram`):
1. **Entry**: Android removes the underline tint of the `EditText`; Windows removes the `TextBox` border (the surrounding `Border` draws the frame).
2. **Picker**: the same flat look on both platforms.
3. **Button**: Android removes the raised shadow animation and the ALL-CAPS text; Windows turns off the system focus rectangle.

Visible differences between Android and Windows (all through `OnPlatform`/`OnIdiom` in `Styles.xaml` and the pages): larger fonts, taller buttons and fully rounded (pill) buttons and cards on Android versus smaller fonts, 40 px buttons and 6-8 px corners on Windows; phone layout with a full-width floating bar versus a fixed-width centred bar on desktop; the 2x2 versus 4x1 dashboard grid.

### Android and Windows side by side

| What | Android | Windows | Where in the code |
|---|---|---|---|
| **Handler: Entry** | The native `EditText` loses its underline tint, so only the card frame is visible. | The native `TextBox` loses its border, so only the card frame is visible. | `HandlerCustomizations.cs` (`ApexEntryLook`, `#if ANDROID` / `#elif WINDOWS`) |
| **Handler: Picker** | The native picker view (a Spinner-like `EditText`) gets a transparent background tint, so it looks like an Entry. | The `ComboBox` border is removed, its title becomes placeholder text, and the empty header row is collapsed so it is as tall as an Entry. | `HandlerCustomizations.cs` (`ApexPickerLook`) |
| **Handler: Button** | The raised shadow animation and ALL-CAPS text are switched off. | The system focus rectangle is switched off. | `HandlerCustomizations.cs` (`ApexButtonFeel`) |
| **Styling: text size** (`OnPlatform`) | Body 15, caption 13, headline 22, stat value 28. | Body 14, caption 12, headline 24, stat value 30. | `Resources/Styles/Styles.xaml` (`BaseLabel`, `CaptionLabel`, `HeadlineLabel`, `StatValueLabel`) |
| **Styling: buttons** (`OnPlatform`) | Height 48, text 16, padding `20,0`, corner radius 24 (pill). | Height 40, text 14, padding `16,0`, corner radius 6. | `Styles.xaml` (`BaseButton`) |
| **Styling: cards, inputs, bar** (`OnPlatform`) | Card corner radius 20 and padding 16; input radius 14; bottom bar radius 32. | Card corner radius 8 and padding 14; input radius 6; bottom bar radius 16. | `Styles.xaml` (`CardBorder`, `InputBorder`, `ChipBorder`), `FloatingBottomBar.xaml` |
| **Layout by device** (`OnIdiom`) | Phone: 2x2 stat cards and tiles, full-width bar, stacked form fields. | Desktop: 4x1 cards and tiles, a fixed 460-wide bar, side-by-side fields, wide side padding. | the pages (see the layout table above) |

Reusable ContentViews with `BindableProperty`: `StatusBadge` (Status), `StatCard` (Title, Value, Accent), `ActionTile` (Title, Subtitle, Command), `FormField` (Caption, Text, ErrorText, Placeholder, InputKeyboard, IsEditable), `ErrorBanner` (Message, ShowRetry, RetryCommand), `FloatingBottomBar` (ActiveRoute).

### Reusable controls and their BindableProperties

| Control | BindableProperties | Where it is used |
|---|---|---|
| `StatusBadge` | `Status` (turned into a colour and a label by converters) | Shipments list rows, shipment details header |
| `StatCard` | `Title`, `Value`, `Accent` | Dashboard (four cards) |
| `ActionTile` | `Title`, `Subtitle`, `Command` | Dashboard quick actions |
| `FormField` | `Caption`, `Text` (two-way), `ErrorText`, `Placeholder`, `InputKeyboard`, `IsEditable` | New / edit shipment form (the API's 400 message appears in `ErrorText`) |
| `ErrorBanner` | `Message`, `ShowRetry`, `RetryCommand` | Every page that calls the API |
| `FloatingBottomBar` | `ActiveRoute` (highlights the tab, no navigation to the active route) | Dashboard, Shipments, Settings |

## 5. MVVM

```
View (XAML page)  ->  ViewModel  ->  IShipmentDataService  ->  ApiShipmentDataService  ->  ApexPostClient (NSwag typed client, sign-in included)  ->  ApexPost API
                                       \-> InMemoryShipmentDataService (sample data, same shapes)
```

* `ObservableObject` (own `SetProperty` with `[CallerMemberName]`), `RelayCommand`, `AsyncRelayCommand` (blocks a second run while one is running, so a double tap sends one request).
* One ViewModel per screen; lists are `ObservableCollection<T>`; `ViewModelBase` has `IsBusy`, `ErrorMessage`, `CanRetry`, `RetryCommand`.
* `CanExecute` of **Save** comes from the form validation; **Sign in** is disabled until both fields have text. The rules and their wording live in two small static classes in `Validation/` (`LoginValidator.IsComplete`, `ShipmentFormValidator.IsComplete` and `.Check`), so the ViewModels only ask them and show the result. They are a convenience only: the API still answers 400 with a message per field, which is shown next to the matching box.
* Taps are commands: the list uses `SelectionChangedCommand`; the floating bar uses its own command; chips use a `TapGestureRecognizer` command.
* Code-behind holds only `InitializeComponent`, the `BindingContext` and purely visual code (the bottom-bar highlight).
* The data service is created once in `App` and passed through constructors; no container, no navigation service class beyond the small static `Navigator`.

**The one-line switch** (`App.xaml.cs`): `new ApiShipmentDataService(ApiClientFactory.Create(ApiAddress.BaseUri, session), session)` or `new InMemoryShipmentDataService(session)`.

**No raw HTTP outside the typed client.** `ApiClientFactory` is the only place that creates an `HttpClient` (to give the typed client its base address, timeout and JWT handler). `ApiShipmentDataService` receives the finished `IApexPostClient`, and no ViewModel, page or control references `HttpClient` at all: `grep -rn HttpClient src/ApexPost.Branch --include=*.cs` finds only `ApiClientFactory.cs`.

## 6. Navigation map

| Screen | Flyout | Stack (push / pop) | Content switching | Bottom bar |
|---|---|---|---|---|
| Sign in | no (it is the window root before the Shell exists) | - | - | - |
| Dashboard | yes, `dashboard` | - | - | yes |
| Shipments | yes, `shipments` | pushes Details | - | yes |
| Shipment details | - | pushed from the list, pushes Edit | Overview / Scan history | - |
| New shipment | yes, `newshipment` | - | - | - |
| Edit shipment | - | pushed from Details, popped on save, delete or cancel | - | - |
| Settings | yes, `settings` | - | - | yes |

* Start: `LoginPage` is the window's root. After a successful sign-in the root becomes `AppShell`. Sign out (flyout item, Settings button) or any 401 puts `LoginPage` back (a 401 shows "Session expired. Please sign in again.").
* `AppShell` flyout with a header (signed-in user and role) and four `FlyoutItem`s with routes `dashboard`, `shipments`, `newshipment`, `settings`; a Sign out `MenuItem`. `GoToAsync("//shipments")` style absolute routes match them. Shell is never wrapped in a `NavigationPage`.
* List -> details and details -> edit: `Navigation.PushAsync` with the ViewModel passed through the page constructor. After a save, delete or cancel: `PopAsync` / `PopToRootAsync`, and the list and dashboard reload through `ShipmentChangeNotifier`.
* Details: "Overview" / "Scan history" switch two ContentViews.
* The floating bottom bar (a `ContentView` with an `ActiveRoute` property, not a Shell TabBar) goes to `//dashboard`, `//shipments`, `//settings` and does nothing for the active tab.
* **Why tapping the active tab does nothing.** `FloatingBottomBar.NavigateAsync` compares the tapped tab's route with its own `ActiveRoute` (case-insensitive) and returns without navigating when they are equal. Each page sets `ActiveRoute` to its own route (`{x:Static helpers:Routes.Dashboard}` and so on), so the bar always knows the tab it is on. Going to `//dashboard` while already on `//dashboard` would re-create or reload the page for no reason, lose the scroll position, and send an extra request to the API; skipping it keeps the screen as the user left it. The highlight is only visual (`UpdateHighlight` tints the active tab).

## 7. Screens and API endpoints

| Screen | Endpoint(s) |
|---|---|
| Sign in | `POST /auth/login` (through `IApexPostClient.LoginAsync`, hand-written next to the generated client) |
| Dashboard | `GET /v2/shipments` (counts by status, page size 1) |
| Shipments (search = city, status chips, paging) | `GET /v2/shipments?page=&pageSize=&status=&city=` |
| Details | `GET /v2/shipments/{trackingNumber}`, `GET /v2/shipments/{trackingNumber}/scans` |
| New | `POST /v2/shipments` |
| Edit | `PUT /v2/shipments/{trackingNumber}`, `PATCH /v2/shipments/{trackingNumber}/status` |
| Delete | `DELETE /v2/shipments/{trackingNumber}` |
| Settings | none (local) |

Error handling (`ApiErrorMapper`): 400 -> the message under the field named in the validation problem; 401 -> back to sign-in with "Session expired"; 403 -> "You don't have permission"; 404 -> "Shipment not found"; 409 -> the ProblemDetails message; 429 -> "Too many attempts"; network failure or 15 s timeout -> "Can't reach the server" with a Retry button.

## 8. API limitations (stated openly)

* **Sign-in is not in the generated contract.** The OpenAPI contract (`contracts/v2.json`) has no auth endpoint, so NSwag cannot generate it. `LoginAsync` is therefore a small hand-written method in the `ApexPost.Client` project (`ApexPostClient.Login.cs`, in the same partial class and interface as the generated code), and the app calls it like every other client method: no page, ViewModel or service sends a raw HTTP request. The token is kept **in memory only** (secure storage is out of scope).
* **Only active Administrators get a token.** Sign-in as a courier is refused by the API.
* **No "branch" field in the API.** A shipment has a city but no branch. The create/edit form has a **Branch** `Picker`: choosing a branch fills the City box and is also stored as a tag at the start of the special instructions (`[Branch: Derby] leave at the side door`), the one free-text field the API keeps. `BranchTag` writes and reads the tag, so the edit form shows the branch and the instructions separately and the Details page shows a **Branch** row. The API still stores only text; the app adds no business rule. The Country and Status pickers are the other two.
* **No free-text search.** The search box filters by city.
* **Status change is courier-only.** An Administrator saving a changed status receives a real 403, which the app shows as "You don't have permission" (used as the 403 demonstration).
* **HTTPS redirection.** The API always redirects http to https. The Android emulator does not trust the development certificate, so for Android the API is started http-only (see README).
* Out of scope by the brief: compiled bindings, DI container, offline database, device features, animations, automated tests for the app, publishing.
