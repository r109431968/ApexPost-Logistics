# ApexPost Branch App: design (Weeks 7 and 8)

`ApexPost.Branch` is the .NET MAUI app that branch staff use on the ApexPost back end. Staff sign in with their ApexPost
account, see the day's dashboard, browse and search shipments, open a shipment and its scan history, and create, edit or
delete shipments. It runs on **Android** and **Windows** and works on the live ApexPost API (v2) through the Week 4 typed client.
The app keeps no data of its own and adds no business rules: the API decides validation, roles and status changes, and the app
shows the API's answer.

* How to start the API and run the app on each platform: [README.md, Weeks 7–8](README.md#weeks-78-apexpost-branch-app-net-maui)
* Screenshots: [docs/week7-8/](docs/week7-8/) (list in [section 12](#12-screenshots))
* Requirement-by-requirement check: [section 13](#13-requirement-checklist)

Contents: [1 Project structure](#1-project-structure) · [2 Handlers](#2-how-a-maui-control-reaches-the-screen-handlers) ·
[3 XAML decisions](#3-xaml-decisions) · [4 Layouts](#4-layout-per-screen) · [5 Controls and customisation](#5-controls-and-customisation) ·
[6 MVVM](#6-mvvm-structure) · [7 Navigation map](#7-navigation-map) · [8 Screens and API endpoints](#8-screens-and-api-endpoints) ·
[9 Error handling](#9-error-handling) · [10 API limitations](#10-what-the-app-could-not-do-because-the-api-does-not-support-it) ·
[11 Platform notes](#11-platform-notes) · [12 Screenshots](#12-screenshots) · [13 Checklist](#13-requirement-checklist)

---

## 1. Project structure

One MAUI **single project** in the existing solution (`ApexPost.slnx`), .NET 10, `TargetFrameworks` =
`net10.0-android` and (on Windows) `net10.0-windows10.0.19041.0`. Its only project reference is `ApexPost.Client`
(the Week 4 typed client); nothing else from the back end is referenced.

```
ApexPost.Branch/
├─ App.xaml(.cs)              composition root: creates AppSession, the data service (once) and the navigator; swaps the
│                             window root between SignInPage and AppShell
├─ AppShell.xaml(.cs)         Shell flyout: header (signed-in user), 4 FlyoutItems with routes, footer (Sign out)
├─ MauiProgram.cs             UseMauiApp, fonts, handler customisations, XamlCompilation, last-resort error logging
├─ Models/                    the app's own data: Shipment, ShipmentScan, ShipmentPage/Query, ShipmentDraft, UserSession, enums
├─ ViewModels/                one ViewModel per screen + ViewModelBase (IsBusy, error banner, 401 → session end)
├─ Views/                     XAML pages and the two ContentViews of the details page (Overview, Scan history)
├─ Controls/                  reusable ContentViews: StatusBadge, StatCard, FloatingBottomBar, SectionSwitcher, ErrorBanner
├─ Mvvm/                      own ObservableObject, RelayCommand(<T>), AsyncRelayCommand(<T>) (no MVVM NuGet)
├─ Services/                  IShipmentDataService, InMemoryShipmentDataService (Week 7), ApiShipmentDataService (Week 8),
│                             ApiEndpoint, BearerTokenHandler, AccessTokenReader, ApiErrorMapper, DataServiceException,
│                             AppSession, ThemeService, ErrorLog, SampleData
├─ AppNavigation/             Routes (route strings), INavigator + ShellNavigator (GoToAsync, PushAsync, PopAsync, dialogs)
├─ Behaviors/                 AppearingBehavior: runs a ViewModel command when a page appears (no code-behind event)
├─ Converters/  Markup/       value converters; the custom markup extension {markup:StatusColor}
├─ Handlers/                  the two handler-mapper customisations
├─ Resources/                 SHARED: AppIcon, Splash, Fonts (OpenSans), Images (logo), Styles (Colors, Styles), Themes (Light, Dark)
├─ Platforms/Android/         PLATFORM ONLY: MainActivity, MainApplication, AndroidManifest, colors.xml,
│                             xml/network_security_config.xml (Debug: clear text to 10.0.2.2 only)
└─ Platforms/Windows/         PLATFORM ONLY: WinUI App (+ WinUI UnhandledException → error log), Package.appxmanifest, app.manifest
```

* **Shared resources** are declared once in the `.csproj` (`MauiIcon`, `MauiSplashScreen`, `MauiFont`, `MauiImage`) and MAUI
  generates each platform's own sizes and formats at build time (Android mipmaps, Windows PNG assets).
* **Platform folders** hold only code that one platform needs; the build includes `Platforms/Android` only for the Android target
  and `Platforms/Windows` only for the Windows target.
* `WindowsPackageType` is `None` (unpackaged), so `dotnet run` starts the Windows app without installing an MSIX.
* The project has its own small `Directory.Build.props`, because the repository's root props force `net10.0` and
  warnings-as-errors for the back-end projects.

### Multi-target platform abstraction

| Where | What differs per platform | How |
|---|---|---|
| `Services/ApiEndpoint.cs` | **API base address**: Windows `https://localhost:7241/`, Android emulator `http://10.0.2.2:5241/` | `#if ANDROID` ... `#else` ... `#endif`, the one place that holds the address |
| `Platforms/Android/MainApplication.cs` | Android allows clear-text HTTP to `10.0.2.2` in **Debug builds only** | `#if DEBUG [Application(NetworkSecurityConfig = "@xml/network_security_config")]` |
| `Handlers/HandlerCustomizations.cs` | Native view changes (Android `EditText`, WinUI `TextBox` / `ComboBox`) | `#if ANDROID` / `#elif WINDOWS` inside one mapper call |
| `Resources/Styles/Styles.xaml` | Corner radius, padding, font sizes | `{OnPlatform Android=..., WinUI=...}` |
| `AppShell.xaml` and pages | Phone vs desktop layout (drawer vs fixed flyout, 1 vs 2 columns) | `{OnIdiom Phone=..., Default=...}` |

The rest of the app (models, ViewModels, services, XAML) is the same code for both platforms.

---

## 2. How a MAUI control reaches the screen (handlers)

A MAUI control such as `Entry` is a **cross-platform description** of a control (a "virtual view"): it has properties like
`Text`, `Placeholder`, `IsPassword`, but it draws nothing itself. A **handler** connects it to a real **native view**:

```
  XAML: <Entry Text="{Binding UserName}" />
        │
        ▼
  Entry (Microsoft.Maui.Controls)          cross-platform object, implements IEntry
        │  MAUI looks up the handler registered for IEntry
        ▼
  EntryHandler                             one class per control, partial per platform
   ├─ CreatePlatformView()                 creates the native view once
   ├─ PropertyMapper  (Text → MapText, TextColor → MapTextColor, IsPassword → MapIsPassword, Background → ...)
   └─ CommandMapper   (Focus, ...)
        │
        ├─ Android:  AppCompatEditText (MauiAppCompatEditText)  inside the Android view tree
        └─ Windows:  TextBox (MauiPasswordTextBox)              inside the WinUI visual tree
```

1. When the page is shown, MAUI creates the handler for each control (`IEntry` → `EntryHandler`) and calls `CreatePlatformView()`.
2. The handler runs **every mapping** in its `PropertyMapper` once, which copies each MAUI property onto the native view
   (`EditText.Text`, `TextBox.Text`, the text colour, the password mode, and so on).
3. Later, when a bound property changes (for example the ViewModel sets `UserName`), only the matching mapping runs again.
4. Native events (the user types) flow back: the handler updates `Entry.Text`, and the two-way binding updates the ViewModel.
5. Measuring and arranging go through MAUI's cross-platform layout engine; the native view is sized to the result.

Because every property goes through the mapper, an app can change **all** controls of a type on one platform by adding or
wrapping a mapping (section 5.2), without subclassing the control or writing a custom renderer.
Other examples in this app: `Picker` → `PickerHandler` → Android `MauiPicker` (an `EditText` that opens a dialog) / WinUI `ComboBox`;
`Button` → `ButtonHandler` → Android `MaterialButton` / WinUI `Button`; `CollectionView` → Android `RecyclerView` / WinUI `ListView`.

---

## 3. XAML decisions

### 3.1 Syntax and hierarchy

* Every screen is XAML with the hierarchy **page → layout → controls** (for example `ContentPage → Grid → ScrollView →
  VerticalStackLayout → Border → Grid → Entry`). C# builds no UI.
* `x:Class` ties each XAML file to its code-behind partial class (`ApexPost.Branch.Views.ShipmentsPage`); `x:Name` names the few
  elements that code or bindings refer to (`ContentHost`, `Root` in controls, `ShipmentsContent` in AppShell);
  `xmlns:controls="clr-namespace:ApexPost.Branch.Controls"`, `xmlns:nav`, `xmlns:markup`, `xmlns:behaviors` bring in the app's own
  types.
* **Property-element syntax** where an attribute string is not enough: the `PrimaryButton` padding is an
  `<OnPlatform x:TypeArguments="Thickness">` object written as a child element (`Styles.xaml`), the floating button's margin is an
  `<OnIdiom>` element (`ShipmentsPage.xaml`), and `Shell.FlyoutHeader`, `Shell.ItemTemplate`, `CollectionView.ItemTemplate`,
  `CollectionView.EmptyView`, `ContentPage.Behaviors` are property elements.
* **Attached properties**: `Grid.Row`, `Grid.Column`, `Grid.ColumnSpan` (forms, cards, page rows), `AbsoluteLayout.LayoutBounds`
  and `AbsoluteLayout.LayoutFlags` (floating button), `SemanticProperties.Description`, `Shell.NavBarIsVisible`.

### 3.2 XAML compilation (XamlC)

`[assembly: XamlCompilation(XamlCompilationOptions.Compile)]` in `MauiProgram.cs` keeps XAML compilation on for the whole
assembly (it is also the default). At build time XamlC turns each XAML file into IL code that creates the objects directly,
instead of shipping the XAML text and parsing it with reflection when the page opens. What we gain:

* **Errors at build time**: a wrong property name, a missing `StaticResource` type or a bad `x:Class` stops the build instead
  of crashing the app on the device when the page opens.
* **Faster page loading**, especially on Android: no XML parsing and much less reflection at run time.
* **Smaller app**: the XAML text does not have to be embedded and read at run time.

The project disables two XamlC *warnings* (`XC0022`, `XC0025`) that ask for compiled bindings (`x:DataType`); compiled bindings
are out of scope for this assignment.

### 3.3 Resources, styles and themes

| File | Holds |
|---|---|
| `Resources/Styles/Colors.xaml` | Brand colours (navy, blue, orange) and one colour per shipment status (`StatusInTransitColor`, ...) |
| `Resources/Themes/LightTheme.xaml`, `DarkTheme.xaml` | The **same keys** with light and dark values: `PageBackgroundColor`, `SurfaceColor`, `TextPrimaryColor`, `PrimaryColor`, `BorderColor`, `FlyoutBackgroundColor`, `NavBarColor`, ... |
| `Resources/Styles/Styles.xaml` | **Implicit** styles (no key: every `ContentPage`, `Label`, `Button`, `Entry`, `Picker`, `Switch`, `Border`, ...) and **explicit** styles (with a key: `TitleLabel`, `FieldLabel`, `ErrorLabel`, `PrimaryButton`, `CardBorder`, `InputBorder`, `NavBarButton`, ...) |
| `App.xaml` | Merges the dictionaries and declares the converters |

* **BasedOn**: `SecondaryButton`, `DangerButton`, `ChipButton`, `SelectedChipButton`, `FabButton`, `NavBarButton`,
  `NavBarButtonActive`, `SegmentButton`, `SegmentButtonSelected` and the implicit `Button` style are all `BasedOn="{StaticResource PrimaryButton}"`;
  `SelectedChipButton` is based on `ChipButton`. Shared values live once.
* **Runtime theme switch**: every colour that depends on the theme is used as `{DynamicResource ...}`. `ThemeService` replaces
  the merged `LightTheme` dictionary with `DarkTheme` (or back) and sets `Application.UserAppTheme`; every DynamicResource
  updates at once on every open screen, Shell included. The choice is saved in `Preferences` and dark is the default.
  The switch is on the sign-in page (button) and in Settings (Switch, two-way bound).
* `{StaticResource}` is used for things that never change at run time: styles, converters, the status colours.
* Lesson learned: since .NET 8 a value set locally on a control wins over a later `SetDynamicResource` from code, so the bottom
  bar and the section switcher highlight the current item by switching **styles** (`NavBarButtonActive` / `NavBarButton`), not
  by setting a colour in code.

### 3.4 Markup extensions

| Extension | Example in the app |
|---|---|
| `{StaticResource}` | `Style="{StaticResource CardBorder}"`, `Converter={StaticResource StatusToColor}` |
| `{DynamicResource}` | `BackgroundColor="{DynamicResource PageBackgroundColor}"` in styles, Shell colours, error banner (theme switch) |
| `{Binding}` + converter | status → badge colour (`StatusToColor`), enum → words (`EnumToText`: `OutForDelivery` → "Out for delivery"), UTC → local time (`UtcToLocal`), text → visible (`HasText`), `Not` |
| `{Binding}` + `StringFormat` | weight `'{0:0.00} kg'` → "2.50 kg", `'Created {0:dd MMM yyyy, HH:mm}'`, `'{0} shipments in total'`, `'Data: {0}'` |
| `{x:Static}` | `Route="{x:Static nav:Routes.Shipments}"` on FlyoutItems and `ActiveRoute="{x:Static nav:Routes.Dashboard}"` on the bottom bar, so XAML and `GoToAsync("//shipments")` use the same constant |
| `{OnPlatform}` | Button corner radius `{OnPlatform Android=22, WinUI=6}`, font sizes, card padding, Picker title (Android only) |
| `{OnIdiom}` | `FlyoutBehavior="{OnIdiom Phone=Flyout, Default=Locked}"`, card and form `Grid.Row`/`Grid.Column`/`Grid.ColumnSpan`, title sizes |
| `{x:Reference}`, `{RelativeSource}` | controls bind to themselves (`Source={x:Reference Root}`); filter chips reach the page ViewModel's `FilterCommand` through `RelativeSource AncestorType` |
| **Custom: `{markup:StatusColor}`** | `Markup/StatusColorExtension.cs`, an `IMarkupExtension<Color>` with `[ContentProperty]`: `AccentColor="{markup:StatusColor InTransit}"` gives each dashboard card the colour of its status from the same palette as the badges |

---

## 4. Layout per screen

Every layout is used where it is the right tool; the reason is also written at the top of each XAML file.

| Screen | Layout(s) and why (one line each) |
|---|---|
| Sign-in | **Grid** (top bar row with the theme button + form row) and a **VerticalStackLayout** for the form, because the fields simply stack one under the other; **ScrollView** so the form stays reachable when the phone keyboard is open; max 440 px wide on a desktop. |
| Dashboard | **Grid** for the statistic cards because they are a table of equal cells (4 in a row on a desktop, 2 × 2 on a phone through `{OnIdiom}` Row/Column/ColumnSpan); **FlexLayout** (Wrap) for the quick-action buttons so they flow onto a new line on a narrow screen; page **Grid** `*,Auto` keeps the bottom bar in the last row. |
| Shipments list | **AbsoluteLayout** so the round "+" (new shipment) button floats over the bottom right of the list; **FlexLayout** (Wrap) for the status filter chips; an inner **Grid** gives the CollectionView the remaining height (never inside a ScrollView or StackLayout, which would break its scrolling); **HorizontalStackLayout** for the paging row. |
| Shipment details | **Grid** with Auto header rows and a `*` content host, so the scan list gets a bounded height; the Overview is a label/value **Grid** (Auto label column, `*` value column) inside a **ScrollView** because it can be longer than a phone screen. |
| Scan history (section) | **Grid** that gives the second CollectionView all remaining height (it scrolls by itself, no ScrollView around it). |
| Create / edit shipment | **ScrollView** around a long form; the fields sit in a **Grid** for alignment: two columns on a desktop, one column on a phone (`{OnIdiom}` positions); **HorizontalStackLayout** for Save / Cancel / Delete. |
| Settings | **ScrollView** with cards in a **VerticalStackLayout**; inside a card a **Grid** puts the Switch next to its text. |
| Shell flyout header | **VerticalStackLayout** (logo, app name, signed-in user). |
| Floating bottom bar | **Grid** with three equal columns inside a rounded Border. |

**Phone and desktop**: the flyout is a drawer on a phone and stays open (Locked) on a desktop; cards and form fields change from
one column (phone) to several columns (desktop) with `{OnIdiom}`; the sign-in and form content has a maximum width, so it does not
stretch across a wide desktop window; padding and title sizes are smaller on a phone.

---

## 5. Controls and customisation

### 5.1 Screens and their controls

| Screen | Controls |
|---|---|
| Sign-in | `Entry` user name (`Keyboard="Plain"`, `ReturnType="Next"`, focus moves to the password), `Entry` password (`IsPassword="True"`, `ReturnType="Go"`, `ReturnCommand` = sign in), sign-in `Button` disabled until both fields are filled (`CanExecute`), `ActivityIndicator`, error banner ("Wrong user name or password.", "Can't reach the server" + Try again, "Too many attempts", "Session expired" notice) |
| Dashboard | 4 `StatCard`s (shipments today, in transit, delivered, failed), total, quick-action `Button`s (New shipment, Find a shipment, Refresh, Settings), last update time |
| Shipments list | search `Entry` (`ReturnCommand` = search), Search/Clear buttons, status filter chips, `RefreshView` + `CollectionView` with `ItemTemplate`, `EmptyView` and a `StatusBadge` per item, `SelectionChangedCommand`, Previous/Next paging, floating "+" button |
| Shipment details | `SectionSwitcher` (Overview / Scan history), Overview: label/value table, latest scan, Edit and Delete buttons; Scan history: second `CollectionView` with its own `EmptyView` |
| Create / edit | `Entry` fields (tracking number, weight with `Keyboard="Numeric"`, name, phone with `Keyboard="Telephone"`, address, city), status `Picker` (edit mode), an error label under every field, Save / Cancel / Delete (with a confirmation dialog) |
| Settings | theme `Switch`, API address in use, signed-in user and session end, Sign out |

### 5.2 Handler customisations (handler mapper)

Both are in `Handlers/HandlerCustomizations.cs`, registered once in `MauiProgram`, with the platform code under `#if`:

1. **`EntryHandler.Mapper.AppendToMapping("ApexPostBorderlessEntry", ...)`** adds a step **after** MAUI's own mappings for every `Entry`:
   * Android: `PlatformView.BackgroundTintList = Transparent` removes the native **underline** of the `EditText`.
   * Windows: removes the WinUI `TextBox` **border, background and the coloured focus line** (border thickness 0 and transparent
     brushes for every state in the TextBox's resources).
   The rounded `InputBorder` style then draws the field, the same on both platforms.
2. **`PickerHandler.Mapper.ModifyMapping(nameof(IView.Background), ...)`** **wraps** MAUI's existing Background mapping of every
   `Picker`: it runs MAUI's original code first, then removes the Android underline and the WinUI `ComboBox` border, so the status
   Picker matches the Entries on the same form.

A cosmetic change must never stop the app, so the WinUI part is inside `try/catch` and writes to the error log. This was found the
hard way: storing a `Thickness` in `TextBox.Resources` threw `COMException 0x800F0902` inside a WinUI callback and closed the app at
start-up (`0xc000027b` in Event Viewer). Now only brushes go into the resources, and the border width is set on the control.

### 5.3 Platform-specific styling (visible differences)

| Element | Android | Windows | Where |
|---|---|---|---|
| Buttons: corner radius | 22 (pill shape, Material feel) | 6 (Fluent feel) | `PrimaryButton` style, `{OnPlatform}` |
| Buttons: padding | larger touch target | compact | property-element `<OnPlatform x:TypeArguments="Thickness">` |
| Text size of buttons, entries and labels | 15–16 | 14 | `{OnPlatform Android=16, WinUI=14}` |
| Card padding | 16 | 20 | `CardBorder` style |
| Status Picker | title "Choose the new status" on the choice dialog | no title (a WinUI ComboBox shows the title as a second label) | `ShipmentEditPage.xaml` |
| Field chrome | underline removed by the Entry handler | border and focus line removed by the Entry handler | section 5.2 |

### 5.4 Reusable controls (ContentView + BindableProperty)

| Control | BindableProperty | Used on |
|---|---|---|
| `StatusBadge` | `Status` → colour and words | list items, details header |
| `StatCard` | `Title`, `Value`, `Caption`, `AccentColor` | dashboard (4 times) |
| `FloatingBottomBar` | `ActiveRoute` → highlights the current page, does not navigate to it again | dashboard, list, new shipment, settings |
| `SectionSwitcher` | `SelectedSection` + `SectionSelected` event | details page |
| `ErrorBanner` | binds to `ViewModelBase` (`ErrorMessage`, `CanRetry`, `RetryCommand`) | every screen |

---

## 6. MVVM structure

```mermaid
flowchart LR
    V["View (XAML page / ContentView)<br/>XAML only; code-behind:<br/>InitializeComponent, BindingContext,<br/>purely visual code"]
    VM["ViewModel<br/>state, commands, IsBusy,<br/>error messages"]
    S["IShipmentDataService"]
    IM["InMemoryShipmentDataService<br/>(Week 7)"]
    API["ApiShipmentDataService<br/>(Week 8)"]
    C["ApexPost.Client<br/>(Week 4 typed client)"]
    B["ApexPost.Api v2<br/>(JWT, ProblemDetails)"]
    M["Models<br/>Shipment, ShipmentScan, ..."]
    V -- "data binding + commands" --> VM
    VM -- "async calls" --> S
    S --- IM
    S --- API
    API -- "HttpClient + BearerTokenHandler" --> C
    C -- "HTTPS / Bearer JWT" --> B
    VM -. uses .-> M
    S -. returns .-> M
```

* **Views** hold XAML only. Code-behind does only `InitializeComponent`, sets the `BindingContext` (the ViewModel passed into the
  page constructor) and, in two places, purely visual work: the sign-in page moves the focus to the password field, and the details
  page puts the Overview or Scan history ContentView into its content host.
* **ViewModels** hold the state and the behaviour. **Only ViewModels** use `IShipmentDataService`; pages never call the API.
* **Models** hold the data (the app's own classes; the API's DTOs are mapped in `ApiShipmentDataService` only).
* The data service is **created once** in `App` and passed to the ViewModels through their constructors. No DI container.
* **Own base classes** in `Mvvm/` (no MVVM NuGet):
  * `ObservableObject`: `INotifyPropertyChanged`, `SetProperty(ref field, value, [CallerMemberName])`, `OnPropertyChanged`.
  * `RelayCommand` / `RelayCommand<T>`: `ICommand` with `CanExecute`, `CanExecuteChanged` and `RaiseCanExecuteChanged()`.
  * `AsyncRelayCommand` / `AsyncRelayCommand<T>`: the same for `Task`-returning work, plus `IsRunning`; `CanExecute` is false while
    it runs, so **a double tap cannot run it twice** (two taps on Save cannot create two shipments).
* Every API call goes through an `AsyncRelayCommand` (sign-in, load, refresh, search, page, save, delete) and `ViewModelBase.RunAsync`,
  which sets **`IsBusy`**, clears the old error, turns a `DataServiceException` into a message (section 9) and never lets an
  exception crash the app.
* **CanExecute follows simple form validation**: Sign in needs both fields; Save needs every required field (and not busy).
  The API stays the final judge and its 400 messages appear next to the fields.
* Lists use **`ObservableCollection`** (shipments, filter chips, scans).
* **Binding modes**: `TwoWay` where the user edits (form fields, search, theme Switch, Picker), `OneWay` for values the ViewModel
  updates (statistics, theme name), `OneTime` for values fixed for the session (API address, user, version).
* **Item taps** use commands: `SelectionChangedCommand="{Binding OpenShipmentCommand}"` with the selected item as parameter; filter
  chips use `Command` + `CommandParameter`. A page's "load on appear" is `AppearingBehavior` bound to `LoadCommand`, not an event
  handler in code-behind.

| Screen | ViewModel |
|---|---|
| Sign-in | `SignInViewModel` |
| Shell (flyout header and footer) | `AppShellViewModel` |
| Dashboard | `DashboardViewModel` |
| Shipments list | `ShipmentsViewModel` |
| Shipment details (Overview + Scan history sections) | `ShipmentDetailsViewModel` |
| Create / edit shipment | `ShipmentEditViewModel` (`ForNew` / `ForEdit`) |
| Settings | `SettingsViewModel` |

---

## 7. Navigation map

```mermaid
flowchart TD
    SI["SignInPage<br/>(window root)"] -- "sign-in OK:<br/>Windows[0].Page = AppShell" --> SH
    SH -- "Sign out, or any 401:<br/>Windows[0].Page = SignInPage<br/>('Session expired')" --> SI
    subgraph SH["AppShell (flyout; header = signed-in user)"]
        D["//dashboard<br/>DashboardPage"]
        L["//shipments<br/>ShipmentsPage"]
        N["//newshipment<br/>ShipmentEditPage (new)"]
        S["//settings<br/>SettingsPage"]
        L -- "PushAsync(new ShipmentDetailsPage(vm))" --> DT["ShipmentDetailsPage"]
        DT -- "PushAsync(new ShipmentEditPage(vm))" --> E["ShipmentEditPage (edit)"]
        E -- "save / delete: PopToRootAsync → list reloads" --> L
        E -- "Cancel: PopAsync" --> DT
        DT -- "delete: PopToRootAsync → list reloads" --> L
        DT -. "content switching:<br/>Overview ⇄ Scan history" .- DT
    end
```

| Technique (StudentHub stage) | Where |
|---|---|
| Sign-in → Shell switch | `App`: `AppSession.Started` sets `Windows[0].Page = new AppShell(...)`; `AppSession.Ended` (Sign out or 401) sets the sign-in page, with "Session expired. Please sign in again." after a 401. Shell is never inside a NavigationPage. |
| **Flyout** (Stage 3) | `AppShell.xaml`: flyout header with the user, FlyoutItems Dashboard, Shipments, New Shipment, Settings with routes `dashboard`, `shipments`, `newshipment`, `settings` (`{x:Static nav:Routes...}`), each ShellContent with its own route, footer with Sign out |
| **GoToAsync with absolute routes** | `ShellNavigator.GoToAsync(Routes.Absolute(Routes.Shipments))` → `Shell.Current.GoToAsync("//shipments")`, used by dashboard quick actions, after creating a shipment, Cancel on the new-shipment form and the bottom bar; the strings are the same constants as the FlyoutItem routes |
| **Stack** (Stage 1) | list → details: `Navigation.PushAsync(new ShipmentDetailsPage(new ShipmentDetailsViewModel(shipment, ...)))` (constructor passing); details → edit: `PushAsync(new ShipmentEditPage(ShipmentEditViewModel.ForEdit(shipment, ...)))`; back with `PopAsync`; after save or delete `PopToRootAsync`, and the list reloads from the API when it appears |
| **Content switching** (Stage 2) | details page: the fixed `SectionSwitcher` raises `SectionSelected`, the page sets `ContentHost.Content` to the Overview or Scan history ContentView; no navigation stack involved |
| **Custom floating bottom bar** (Stage 4) | `FloatingBottomBar` ContentView (not a Shell TabBar) in the last row (`*,Auto`) of Dashboard, Shipments, New Shipment and Settings; `ActiveRoute` BindableProperty highlights the current page and a tap on the active route does nothing |

Out of scope and not used: a navigation service, Shell query parameters and route registration.

---

## 8. Screens and API endpoints

All calls go through `ApiShipmentDataService` → `ApexPost.Client` (`IApexPostClient`). Route names are this API's own.

| Screen | Typed-client method | HTTP call | Notes |
|---|---|---|---|
| Sign-in | `CreateTokenV2Async` | `POST /api/v2/auth/token` | JWT kept in memory (`AppSession`); user name, role, courier id and expiry are read from the token payload |
| Dashboard | `ListShipmentsV2Async(1, 1, status)` × 4 + `ListShipmentsV2Async(page, 50)` | `GET /api/v2/shipments?status=&page=1&pageSize=1` (the answer's `totalCount`) and every page for "today" | 5 counts run in parallel (`Task.WhenAll`) |
| Shipments list | `ListShipmentsV2Async(page, 10, status, city)` | `GET /api/v2/shipments?status=&city=&page=&pageSize=10` | search text "APX-..." opens that shipment directly; other text filters by city |
| Shipment details | `GetShipmentV2Async`, `ListScansV2Async` | `GET /api/v2/shipments/{trackingNumber}`, `GET /api/v2/shipments/{trackingNumber}/scans` | both in parallel; a courier sees only their own scans (the API's rule) |
| Create shipment | `CreateShipmentV2Async` | `POST /api/v2/shipments` | Admin only; always starts in Created |
| Edit shipment | `ReplaceShipmentV2Async`, `UpdateShipmentStatusV2Async` | `PUT /api/v2/shipments/{trackingNumber}`, `PATCH /api/v2/shipments/{trackingNumber}/status` | PUT only if details changed, PATCH only if the status changed |
| Delete shipment | `DeleteShipmentV2Async` | `DELETE /api/v2/shipments/{trackingNumber}` | after a confirmation dialog |
| Settings / Sign out | none | none | clears the in-memory token; back to sign-in |

**JWT on every call**: one `HttpClient` for the life of the app, with `BearerTokenHandler` (a `DelegatingHandler`) that reads the
token from `AppSession` for each request and sets `Authorization: Bearer <token>`. A token that has already expired is treated like a
401 before a request is sent.

**One-line switch**: `App.xaml.cs` creates the data service in one line. Week 7: `new InMemoryShipmentDataService(_session)`;
Week 8: `new ApiShipmentDataService(_session)`. No page or ViewModel changed, because both implement `IShipmentDataService`, return
the same models and throw the same `DataServiceException`. The in-memory service imitates the API on purpose (same seed shipments,
same validation keys and messages, 401/403/404/409/429), so the Week 7 screens already handled every error.

---

## 9. Error handling

`ApiErrorMapper` turns what the typed client throws (`ApiException`, `ApiException<ValidationProblemDetails>`,
`ApiException<ProblemDetails>`) and network failures into one `DataServiceException` with a `Kind`; `ViewModelBase` shows it.

| Response | What the app shows | How |
|---|---|---|
| 400 | The API's messages **next to the matching fields** (+ "Please correct the fields marked below.") | `errors` keys (`WeightKg`, `$.weightKg` or `Recipient.Name` are all accepted) → `ShipmentEditViewModel` field error properties; a message for a field the form does not have goes into the banner |
| 401 | Back to sign-in with **"Session expired. Please sign in again."** | `ViewModelBase` calls `AppSession.End(Expired)`; `App` swaps the root page. On the sign-in page itself a 401 means "Wrong user name or password." |
| 403 | **"You don't have permission to do this."** | e.g. courier007 creates, edits or deletes |
| 404 | **"Shipment not found."** | e.g. search for a tracking number that does not exist |
| 409 | The **`detail` of the ProblemDetails**, word for word | duplicate tracking number, status that cannot move from X to Y, delete when not Created, edit after Delivered/Failed |
| 429 | **"Too many attempts. Please wait a minute and try again."** | the API allows 10 sign-ins per minute |
| Network failure | **"Can't reach the server. Check the connection and try again."** with a **Try again** button | `HttpRequestException`, timeout (15 s), socket or Android Java I/O errors; the button runs the screen's load command again |
| Anything else | "Something went wrong. Please try again." | written to the error log (`%TEMP%\ApexPost.Branch-errors.log` on Windows), never a crash |

---

## 10. What the app could not do because the API does not support it

No back-end change was made (out of scope). These gaps are recorded instead of worked around:

| Wanted by the brief | API situation | What the app does |
|---|---|---|
| Branch **Picker** on the shipment form | A shipment has no branch field, and there is no branches endpoint | no branch Picker; the status Picker is the form's Picker |
| "Shipments **today**" card | No date filter and no summary endpoint | the app reads the list 50 at a time (the API's maximum page size) and counts `createdAtUtc` on today's date in the device's time zone; fine for a branch-sized list, slow for a very large one |
| Free-text search (name, phone, address) | The list filters only by exact `city` and `status`; no search parameter | search box = exact tracking number (opens the details) or exact city |
| Choose a status when **creating** | `POST` always creates in `Created`; the status changes only through `PATCH .../status`, one step forward at a time | status Picker only on the edit form; the API's 409 explains a step that is not allowed |
| Branch-staff role | Roles are only `Admin` and `Courier` | the demo uses `admin` (everything) and `courier007` (read, status change; 403 on create/edit/delete) |
| Edit the tracking number | `PUT` has no tracking-number field | the tracking number is read-only in edit mode |

---

## 11. Platform notes

* **Base addresses** (one place, `Services/ApiEndpoint.cs`): Windows `https://localhost:7241/` (trusted development certificate);
  Android emulator `http://10.0.2.2:5241/`, because the emulator reaches the PC through `10.0.2.2` and does not trust the development
  certificate. For Android the API is started with only its http URL in Development (`scripts/week7-8-start-api.ps1 -Http`), so
  `UseHttpsRedirection` finds no https port and does not redirect. Details in the README.
* **Clear text is Debug-only and limited**: `network_security_config.xml` allows HTTP to `10.0.2.2` and nothing else, and only
  Debug builds point at it. A Release build keeps Android's default (HTTPS only).
* **Token**: in memory only (`AppSession.Current`), gone on sign-out, 401 or app exit. Secure storage on the device is out of scope.
* **Error log**: only exception type, message and the API address are logged; never the token, a password or a request body.

---

## 12. Screenshots

All screenshots are in [docs/week7-8/](docs/week7-8/) and were taken against the **live API**.

**Screenshot rule from the trainer (whiteboard, 19 Dec 2026)**: one Android screenshot (any theme), one Windows screenshot in the
light theme, and every other page of the app on Windows in the dark theme. This replaces "every screen on Android and Windows in
light and dark" from the brief.

| # | Screen / case | Platform, theme | File |
|---|---|---|---|
| 1 | Sign-in | Windows, dark | [w01-sign-in-dark.png](docs/week7-8/w01-sign-in-dark.png) |
| 2 | Dashboard | Windows, dark | [w02-dashboard-dark.png](docs/week7-8/w02-dashboard-dark.png) |
| 3 | Shipments list (chips, badges, paging, floating button) | Windows, dark | [w03-shipments-dark.png](docs/week7-8/w03-shipments-dark.png) |
| 4 | Details: Overview | Windows, dark | [w04-details-overview-dark.png](docs/week7-8/w04-details-overview-dark.png) |
| 5 | Details: Scan history (second CollectionView) | Windows, dark | [w05-details-scan-history-dark.png](docs/week7-8/w05-details-scan-history-dark.png) |
| 6 | New shipment: **400** validation messages next to the fields | Windows, dark | [w06-new-shipment-400-dark.png](docs/week7-8/w06-new-shipment-400-dark.png) |
| 7 | New shipment: **409** duplicate tracking number (ProblemDetails detail) | Windows, dark | [w07-new-shipment-409-dark.png](docs/week7-8/w07-new-shipment-409-dark.png) |
| 8 | Edit shipment (status Picker) | Windows, dark | [w08-edit-shipment-dark.png](docs/week7-8/w08-edit-shipment-dark.png) |
| 9 | Edit: **409** a shipment cannot move from PickedUp to Delivered | Windows, dark | [w09-edit-409-status-dark.png](docs/week7-8/w09-edit-409-status-dark.png) |
| 10 | Delete: **409** only a Created shipment can be deleted | Windows, dark | [w10-delete-409-dark.png](docs/week7-8/w10-delete-409-dark.png) |
| 11 | Delete confirmation dialog | Windows, dark | [w11-delete-confirm-dark.png](docs/week7-8/w11-delete-confirm-dark.png) |
| 12 | **403** courier007 may not create a shipment | Windows, dark | [w12-courier-403-dark.png](docs/week7-8/w12-courier-403-dark.png) |
| 13 | **404** shipment not found (after it was deleted) | Windows, dark | [w13-not-found-404-dark.png](docs/week7-8/w13-not-found-404-dark.png) |
| 14 | Sign-in: wrong user name or password (401 on sign-in) | Windows, dark | [w14-wrong-password-dark.png](docs/week7-8/w14-wrong-password-dark.png) |
| 15 | **429** too many sign-in attempts | Windows, dark | [w15-too-many-429-dark.png](docs/week7-8/w15-too-many-429-dark.png) |
| 16 | **Session expired**: return to sign-in after the token expired (401) | Windows, dark | [w16-session-expired-dark.png](docs/week7-8/w16-session-expired-dark.png) |
| 17 | Network failure with **Try again** (API stopped) | Windows, dark | [w17-network-retry-dark.png](docs/week7-8/w17-network-retry-dark.png) |
| 18 | Settings (theme switch, API address, Sign out) | Windows, dark | [w18-settings-dark.png](docs/week7-8/w18-settings-dark.png) |
| 19 | Settings after the runtime theme switch | **Windows, light** | [w19-settings-light.png](docs/week7-8/w19-settings-light.png) |
| 20 | App installed and started on the Android emulator: sign-in page with the Android address `http://10.0.2.2:5241/` (behind a system dialog of the emulator) | **Android emulator** | [a00-android-app-started.png](docs/week7-8/a00-android-app-started.png) |
| 21 | Shipments list after sign-in | **Android emulator** | *pending, see below* |

**Status of the Android run (20 Dec 2026).** The Android target builds, and the app was installed on the emulator
(`pixel_7_-_api_36_0`, Android 16, WHPX acceleration) and started with the right base address (screenshot 20). On the lab VM the
emulator then froze: Android showed "System UI isn't responding" and Windows marked the emulator window as not responding, before
the sign-in could finish. The VM has no real GPU, so the emulator draws in software (`-gpu swiftshader_indirect`) on the same CPU
as the API and the other tools. The Android sign-in and the list screenshot (21) will be added after checking the emulator setup
with the trainer; the steps are in the README ("Run the app on the Android emulator").

---|---|---|---|
| 1 | Sign-in | Windows, dark | `w01-sign-in-dark` |
| 2 | Dashboard | Windows, dark | `w02-dashboard-dark` |
| 3 | Shipments list | Windows, dark | `w03-shipments-dark` |
| 4 | Details: Overview | Windows, dark | `w04-details-overview-dark` |
| 5 | Details: Scan history | Windows, dark | `w05-details-scan-history-dark` |
| 6 | New shipment: **400** validation next to the fields | Windows, dark | `w06-new-shipment-400-dark` |
| 7 | New shipment: **409** duplicate tracking number | Windows, dark | `w07-new-shipment-409-dark` |
| 8 | Edit shipment | Windows, dark | `w08-edit-shipment-dark` |
| 9 | Edit: **409** status cannot move from PickedUp to Delivered | Windows, dark | `w09-edit-409-status-dark` |
| 10 | Delete: **409** only a Created shipment can be deleted | Windows, dark | `w10-delete-409-dark` |
| 11 | Delete confirmation | Windows, dark | `w11-delete-confirm-dark` |
| 12 | **403** courier007 cannot create | Windows, dark | `w12-courier-403-dark` |
| 13 | **404** shipment not found | Windows, dark | `w13-not-found-404-dark` |
| 14 | **429** too many sign-in attempts | Windows, dark | `w14-too-many-429-dark` |
| 15 | **Session expired** return to sign-in (401) | Windows, dark | `w15-session-expired-dark` |
| 16 | Network failure with Try again | Windows, dark | `w16-network-retry-dark` |
| 17 | Settings | Windows, dark | `w17-settings-dark` |
| 18 | Dashboard | **Windows, light** | `w18-dashboard-light` |
| 19 | Shipments list | **Android emulator** | `a01-android-shipments` |

---

## 13. Requirement checklist

| Part | Requirement | Where / evidence |
|---|---|---|
| 1 | Single MAUI project in the solution, .NET 10, Android + Windows | `ApexPost.Branch/ApexPost.Branch.csproj`, `ApexPost.slnx` |
| 1 | References only `ApexPost.Client` | the one `ProjectReference` in the `.csproj` |
| 1 | Shared Resources (icon, splash, fonts, images, Styles) and Platforms folders | §1 |
| 1 | Multi-target platform abstraction | `ApiEndpoint.cs` (`#if ANDROID`), §1 table |
| 1 | Handler explanation (Entry → EntryHandler → EditText / TextBox) | §2 |
| 2 | XAML hierarchy, x:Class, x:Name, xmlns / clr-namespace | §3.1, every XAML file |
| 2 | Property-element syntax, attached properties | §3.1 |
| 2 | XAML compilation on and explained | `MauiProgram.cs`, §3.2 |
| 2 | StaticResource, DynamicResource, Binding with converter and StringFormat, x:Static, OnPlatform, OnIdiom, custom extension | §3.4, `Markup/StatusColorExtension.cs` |
| 2 | Central Styles with colours, implicit and explicit styles, BasedOn | `Resources/Styles`, §3.3 |
| 2 | Light and dark themes switched at runtime with DynamicResource | `ThemeService`, Settings Switch, screenshots 18 and 19 |
| 3 | Grid, Vertical/HorizontalStackLayout, FlexLayout, AbsoluteLayout, ScrollView, each where it fits; one line per screen | §4 |
| 3 | Phone portrait and Windows desktop sizes | `{OnIdiom}`, §4, screenshot 3 (desktop), 20 (phone) |
| 4 | Sign-in: IsPassword, Keyboard, ReturnType, button disabled until filled, wrong credentials / unreachable message | `SignInPage.xaml`, `SignInViewModel`, §5.1, screenshots 1, 14, 15, 17 |
| 4 | Dashboard: four statistic cards and quick actions | `DashboardPage.xaml`, screenshot 2 |
| 4 | List: CollectionView + ItemTemplate + EmptyView + status badge, search, filters, paging, tap opens details | `ShipmentsPage.xaml`, screenshot 3 |
| 4 | Details: fields + scan history in a second CollectionView | screenshots 4 and 5 |
| 4 | Create/edit: Entry + Picker, validation next to fields, Save/Cancel, Delete with confirmation | screenshots 6, 8, 11 (branch Picker: §10) |
| 4 | Settings: theme switch, API address, Sign out | screenshot 18 |
| 4 | Two handler customisations (AppendToMapping / ModifyMapping), platform code under #if | §5.2 |
| 4 | Two visible Android/Windows styling differences | §5.3, screenshots 3 (Windows) and 20 (Android) |
| 4 | Reusable ContentView with a BindableProperty | §5.4 |
| 5 | Views XAML only; code-behind only InitializeComponent, BindingContext, visual code | §6 |
| 5 | Only ViewModels use the data service; created once in App, passed by constructor; no DI container | `App.xaml.cs`, §6 |
| 5 | Own INotifyPropertyChanged base, RelayCommand, AsyncRelayCommand (CanExecute, CanExecuteChanged, raise method); no MVVM NuGet | `Mvvm/`, §6 |
| 5 | One ViewModel per screen; ObservableCollection; one-way and two-way bindings | §6 |
| 5 | AsyncRelayCommand for API calls: IsBusy, no double run, errors as messages | `AsyncRelayCommand`, `ViewModelBase.RunAsync`, §6 |
| 5 | CanExecute for sign-in and save; 400 next to fields | §6, screenshot 6 |
| 5 | Item taps through commands | `SelectionChangedCommand`, §6 |
| 6 | Starts on sign-in; root becomes AppShell; sign out or 401 returns to sign-in | §7, screenshot 16 |
| 6 | Flyout header with user; FlyoutItem routes Dashboard, Shipments, New Shipment, Settings; no NavigationPage | `AppShell.xaml`, §7 |
| 6 | GoToAsync with absolute routes that match the FlyoutItem routes | `Routes`, `ShellNavigator`, §7 |
| 6 | PushAsync with constructor passing; PopAsync / PopToRootAsync and list refresh | `ShellNavigator`, §7 |
| 6 | Content switching Overview / Scan history | `ShipmentDetailsPage`, screenshots 4 and 5 |
| 6 | Custom floating bottom bar with ActiveRoute, no re-navigation to the active route | `FloatingBottomBar`, §7 |
| 7 | ApiShipmentDataService over the typed client, JWT on every call | §8 |
| 7 | Same shapes in memory; switch without page/ViewModel changes (one line) | §8, `App.xaml.cs` |
| 7 | All flows live on Windows and Android | Windows: screenshots 1–19. Android: built, installed and started (20); sign-in and list on Android pending (§12) |
| 7 | 400, 401, 403, 404, 409, 429, network handled as required | §9, screenshots 6, 7, 9, 10, 12–17 |
| 7 | Base address per platform in one place, documented in README | `ApiEndpoint.cs`, README |
| 8 | MAUI-DESIGN.md sections, screenshots, README, Git branch + PR, AI note | this file, README, branch `week7-8-maui` |
