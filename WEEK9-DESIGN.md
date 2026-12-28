# Week 9 design: ApexPost Branch Operations Toolkit

Week 9 extends the Weeks 7–8 app `ApexPost.Branch` (.NET 10 MAUI, Android + Windows) with seven branch tools that use the
device: a scanner, counter intake with photo and GPS, a dispatch bag, a shipment label, a CSV import, a nearest-branch finder and
an end-of-day report. The ApexPost API is **not changed**; everything it cannot do is listed in [section 12](#12-api-gaps).

The decisions D1–D8 and their measurements are in **DECISIONS.md, written by the student** (not by AI). This file describes
how the app is built and which values it uses by default; it does not argue the decisions.

| Part | Where |
|---|---|
| A Compiled bindings, converters, StringFormat | [§3](#3-compiled-bindings-everywhere), [§6](#6-converters-and-stringformat) |
| B Shell routes, query parameters, results | [§2](#2-routes-and-passing-data) |
| C CommunityToolkit.Mvvm and Toolkit behaviors | [§4](#4-communitytoolkitmvvm-before-and-after), [§5](#5-behaviors) |
| D Seven use cases, permissions, Windows fallbacks | [§7](#7-the-seven-use-cases), [§8](#8-permissions) |
| E Resource dictionaries and themes | [§9](#9-resource-dictionaries-and-themes) |
| F Scanner overlay, grouped lists, handler, platform style, feedback | [§10](#10-ui-controls-and-customisation) |
| H Branch, docs, screenshots, sample CSV, AI note | [§14](#14-evidence-and-submission) |

## 1. Packages

Only the packages the brief allows were added (`ApexPost.Branch/ApexPost.Branch.csproj`):

| Package | Version | Used for |
|---|---|---|
| CommunityToolkit.Mvvm | 8.4.2 | `[ObservableProperty]`, `[RelayCommand]`, `ObservableObject` (§4) |
| CommunityToolkit.Maui | 16.0.0 | `EventToCommandBehavior`, five converters, `FileSaver` (UC7). 16.0.0 is the last version for net10. |
| ZXing.Net.Maui.Controls | 0.10.4 | the one barcode library: camera scanner (UC1–UC3) and QR / Code 128 generator (UC4) |

`Microsoft.Maui.Controls` moved to 10.0.130 because CommunityToolkit.Maui 16 needs 10.0.90 or later. No other package was
added (the Weeks 7–8 debug logger was removed because it needed one).

## 2. Routes and passing data

### Route table

Flyout pages are `ShellContent` items (`//dashboard`, `//shipments`, `//newshipment`, `//settings`). The ten Week 9 routes
are registered once in the `AppShell` static constructor (`Routing.RegisterRoute`); names live in `AppNavigation/Routes.cs`.
Every page is created by the DI container, so it receives its ViewModel in the constructor; no page takes data in its
constructor any more.

| Route | Page | Parameters | Opened from | Goes back with |
|---|---|---|---|---|
| `shipment-details` | ShipmentDetailsPage | `trackingNumber` | list (tap), scanner (found), create | – |
| `shipment-edit` | ShipmentEditPage | `mode=edit\|new`, `trackingNumber` | details (Edit), scanner ("Create shipment", tracking number filled in) | – |
| `scanner` | ScannerPage | `purpose=find\|intake\|bag` | bottom bar **Scan** (global), dashboard, intake, dispatch bag | `scanResult` (intake), `bagChanged` (bag) |
| `intake` | IntakePage | `trackingNumber` | details (Receive at counter) | – |
| `dispatch-bag` | DispatchBagPage | – | dashboard | – |
| `bag-summary` | BagSummaryPage | `bag` = **DispatchBag object** | dispatch bag (Close bag) | – |
| `label` | LabelPage | `trackingNumber` | details (Print label) | – |
| `csv-import` | CsvImportPage | – | dashboard | – |
| `branch-finder` | BranchFinderPage | – | dashboard | – |
| `day-report` | DayReportPage | – | dashboard | – |

### Three ways to pass data

1. **Simple query parameters** in the URI, built in one place (`Routes.Details(tn)`, `Routes.Edit(tn)`, `Routes.Create(tn)`,
   `Routes.ScannerFor(purpose)`, `Routes.IntakeFor(tn)`, `Routes.LabelFor(tn)`), for example
   `shipment-details?trackingNumber=APX-10000001`. The ViewModel reads them in `IQueryAttributable.ApplyQueryAttributes`.
2. **A complex object** with `ShellNavigationQueryParameters`: Close bag sends the whole `DispatchBag` to `bag-summary`
   (`DispatchBagViewModel.CloseBagAsync`). `ShellNavigationQueryParameters` are single-use, so the object is not kept in the
   navigation stack.
3. **A result for the previous page**: the scanner returns with `GoToAsync("..", parameters)`. In intake mode it returns
   `scanResult` (the label check); in bag mode `bagChanged`, and the bag page refreshes.

Rule used (decision D6, default in code): pass the **ID** and reload from the API when the data lives in the API
(details, edit, label, intake), so a page never shows stale data; pass the **object** only when it exists on the device alone
(the dispatch bag has no ID the API knows).

### Relative routes

| Navigation | URI | Effect |
|---|---|---|
| Back | `..` | `INavigationService.GoBackAsync()` (optionally with a result) |
| Scanner → found shipment | `../shipment-details?trackingNumber=…` | replaces the scanner, so Back from the details does not reopen the camera |
| Scanner → unknown → Create | `../shipment-edit?mode=new&trackingNumber=…` | replaces the scanner with the create form |
| Create (from a route) → saved | `../shipment-details?trackingNumber=…` | replaces the form with the new shipment |
| Delete from the edit page | `../..` | back past the details of the deleted shipment |
| Flyout pages | `//dashboard`, `//shipments` … | absolute, as in Weeks 7–8 |

ViewModels never touch pages or `Shell.Current`: they call `INavigationService` (`ShellNavigationService` wraps
`Shell.Current.GoToAsync` on the main thread and logs a failed navigation). The flyout and the floating bottom bar still work;
the bar has a new **Scan** button in the middle that pushes `scanner?purpose=find` on top of the current page.

## 3. Compiled bindings everywhere

* `x:DataType` is set on **every** page, ContentView (including the reusable controls) and DataTemplate. Where the items of a
  control are a different type from the page, the binding gets its own type: the Picker items
  (`<Binding Path="Text" x:DataType="vm:PhotoSizeOption" />`) and the status chips' `RelativeSource` command binding.
* A binding that is not compiled **fails the build** (`ApexPost.Branch.csproj`):
  * `MauiXamlInflator=XamlC`: MAUI 10 inflates XAML at runtime in Debug unless XamlC is chosen, so without it the checks would
    run in Release only.
  * `MauiStrictXamlCompilation=true`: otherwise MAUI turns XC0022/XC0025 back into warnings.
  * `WarningsAsErrors` XC0022 (binding without `x:DataType`) and XC0025 (binding with `Source` not compiled);
    `MauiEnableXamlCBindingWithSourceCompilation=true` compiles bindings with a `Source` too.
* Code-behind uses typed bindings only where code creates a view (the camera, §7 UC1):
  `camera.SetBinding(CameraBarcodeReaderView.IsDetectingProperty, static (ScannerViewModel vm) => vm.IsDetecting)`.

**Two-way bindings**: the sign-in and shipment forms, every Settings option (RadioButtons, Steppers, Slider, Switches,
Picker, Entry), the intake form (condition Picker, notes Editor), the CSV import option (Switch "Stop at the first row the API
refuses"), the day report's DatePicker, the scanner's manual entry and the label page's test text.

## 4. CommunityToolkit.Mvvm: before and after

The hand-written `Mvvm/ObservableObject.cs`, `RelayCommand.cs` and `AsyncRelayCommand.cs` (149 lines of code) are deleted, as is
`Behaviors/AppearingBehavior.cs` (replaced by the Toolkit `EventToCommandBehavior`). All ViewModels are now `partial` and use
the source generators. Example: `SignInViewModel`.

**Before (Weeks 7–8)**, every property and command written by hand:

```csharp
public sealed class SignInViewModel : ViewModelBase
{
    private string _userName = "";

    public SignInViewModel(...)
    {
        SignInCommand = new AsyncRelayCommand(SignInAsync, CanSignIn);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
    }

    public AsyncRelayCommand SignInCommand { get; }

    public string UserName
    {
        get => _userName;
        set
        {
            if (SetProperty(ref _userName, value))
                SignInCommand.RaiseCanExecuteChanged();
        }
    }
    // … the same again for Password and Notice (+ OnPropertyChanged(nameof(HasNotice)))

    protected override void OnBusyChanged() => SignInCommand.RaiseCanExecuteChanged();

    private bool CanSignIn() => !IsBusy && !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);
}
```

**After (Week 9)**, the generator writes the property bodies and the commands:

```csharp
public sealed partial class SignInViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? Notice { get; private set; }

    private bool CanSignIn() => !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    // Disabled while it runs, so a double tap signs in once (no IsBusy check needed any more).
    [RelayCommand(CanExecute = nameof(CanSignIn), AllowConcurrentExecutions = false)]
    private async Task SignInAsync() { … }
}
```

What changed: no backing fields, no `SetProperty` / `RaiseCanExecuteChanged` calls, no command properties; "only once at a time"
is `AllowConcurrentExecutions = false` instead of an `IsBusy` test in every `CanExecute`. Partial properties (not fields) are
used because fields with `[ObservableProperty]` are not trimming/AOT-safe on Windows (MVVMTK0045); they are initialised in the
constructor.

Toolkit features used across the app:

| Feature | Where |
|---|---|
| `[ObservableProperty]` + `[NotifyPropertyChangedFor]` | every ViewModel (`Notice → HasNotice`, `PhotoPath → HasPhoto, PhotoButtonText`, `Fix → Position, HasFix` …) |
| `[RelayCommand]` with `CanExecute` + `[NotifyCanExecuteChangedFor]` | Sign in, Save (edit form, intake), Enter (scanner manual entry), Import, Close bag, Export CSV, Remove photo |
| `AllowConcurrentExecutions = false` | every command that calls the API, the camera, the GPS or a file dialog |
| `CancellationToken` in an async `[RelayCommand]` | `ImportCommand` (UC5): its token is linked to the one `CancelImportCommand` cancels, `ExportCommand` (UC7). (Found in testing on Android: after Cancel, the request in flight could end with an exception that was not a cancellation; it escaped the command and the app crashed. Now any error after Cancel ends the import as cancelled, an unexpected error ends the import with a message, and the cancel itself runs on a worker thread instead of the generated `IncludeCancelCommand`.) |
| partial `OnXChanged` methods | Settings saves each option; the edit form clears a field's error when it changes; the report reloads when the day changes |
| `ObservableObject` for list items | `CsvImportRow` (state and message change during the import), `StatusFilterOption` |

## 5. Behaviors

| Behavior | Kind | Where | What it does |
|---|---|---|---|
| `EventToCommandBehavior` | Toolkit | every page's `Appearing`; `SelectionChanged` of the shipment list and the branch list; scanner `Disappearing` | runs the ViewModel's command instead of a code-behind event |
| ↳ note | | | Toolkit behaviors do not take the BindingContext of their control (they can be shared through styles), so each one gets `BindingContext="{Binding BindingContext, Source={x:Reference ThisPage}, x:DataType=ContentPage}"`. Without it the command is never found and nothing runs (found when testing on Windows). |
| `TrackingNumberBehavior` | own (`Behavior<Entry>`) | edit form, scanner manual entry | upper-cases as you type, refuses a key that cannot lead to `APX-12345678`, max 12 characters, red text while incomplete, `IsValid` |
| `NumericRangeBehavior` | own (`Behavior<Entry>`) | edit form weight | red text while the value is not a number between `Minimum` and `Maximum` (0.1–70 kg, the API's range, from `ShipmentRules`); accepts "2.5" and the device's own separator |

## 6. Converters and StringFormat

| Converter | Kind | Used for |
|---|---|---|
| `StatusToColorConverter` | own | status bar of each shipment card, filter chips |
| `EnumToTextConverter` | own | status names, CSV row state ("OutForDelivery" → "Out for delivery") |
| `UtcToLocalTimeConverter` | own | created / updated / scan times |
| `PhotoPathToImageSourceConverter` | own | intake photo (file under AppDataDirectory → image, placeholder when missing) |
| `CoordinatesConverter` | own | `Location` → "18.5204° N, 73.8567° E" (parameter = decimals) on intake, details, branch finder, day report |
| `DistanceConverter` | own | metres → "850 m" / "2.4 km" / "125 km" in the branch list |
| `CsvRowStateToColorConverter` | own | colour bar and message colour of each CSV row |
| `BagFillToColorConverter` | own | bag counter and progress bar: green, amber from 80 %, red when full |
| `IsStringNotNullOrWhiteSpaceConverter` (`HasText`) | Toolkit | show a label only when it has text |
| `InvertedBoolConverter` (`Not`) | Toolkit | "not received yet", camera-off panel |
| `IsNotNullConverter` | Toolkit | accuracy line only when there is a value |
| `IntToBoolConverter` | Toolkit | import progress only when there are valid rows |
| `BoolToObjectConverter` (`TorchText`) | Toolkit | "Torch on" / "Torch off" |

StringFormat: weight `{0:0.00} kg`; dates `{0:dd MMM yyyy, HH:mm}` and times `{0:HH:mm:ss}`; accuracy `Accuracy ± {0:0} m`;
distance `{0} away` (after the converter); progress with `MultiBinding` `{0} of {1} imported · {2} created · {3} refused`;
bag `{0} of {1}`; CSV row `Line {0} · {1}`; settings values (`Up to {0} parcels in one bag`, `JPEG quality: {0}`,
`Give up after {0} seconds`).

## 7. The seven use cases

Default values in code (all can be changed in Settings; the choice and reasons are DECISIONS.md):
bag limit 20; photo longest side 1600 px, JPEG quality 60, photos kept 30 days, EXIF removed; GPS Medium accuracy, 10 s timeout,
no last-known fallback; CSV import continues after a refused row, at most 200 rows; ZXing reads QR and Code 128 only.

### UC1 Scan to find (scanner)

Bottom bar **Scan** → `scanner?purpose=find`. The camera permission is asked when the page appears. A decoded value (or a
typed one) that is not `APX-` + 8 digits is refused with a red flash; a valid one is looked up (`GET /shipments/{tn}`):
found → `../shipment-details?…`; 404 → "APX-… is not in the system" with **Create shipment**
(`../shipment-edit?mode=new&trackingNumber=…`) and **Scan again**. Torch toggle on the camera; manual entry is always under it.
The panel shows the last decoded value with its format ("Last scan: … (QrCode, camera)") and the decode time since the camera
was ready (decision D1 evidence). The same value is ignored for 2.5 s so one label is not read twice.
*Windows*: no camera scanning (ZXing has no Windows camera); the page says so and offers manual entry only.

### UC2 Counter intake (camera, GPS, storage)

Details → **Receive at counter** → `intake?trackingNumber=…`.
* Photo: `MediaPicker.CapturePhotoAsync` after the camera permission, with `MaximumWidth/Height`, `CompressionQuality`,
  `RotateImage=true`, `PreserveMetaData=false` from Settings. Saved as `AppDataDirectory/photos/{tn}_{time}.jpg`; size, pixel limit
  and quality are shown (D2 evidence). **Retake** replaces it (the unsaved one is deleted), **Remove** clears it.
* Condition Picker (Good, Damaged, Wet, Opened) and Notes (Editor, max 500 characters).
* **Mark received here**: one GPS fix with the accuracy and timeout from Settings; shows coordinates, accuracy, fix time and how
  long it took (D3 evidence). Timeout → last known location only if allowed in Settings, marked as such.
* **Check label** opens `scanner?purpose=intake`, which returns the scanned value: match → green "Label checked", mismatch → red.
* **Save intake** writes the record to `AppDataDirectory/intake/records.json` (one per tracking number; a new intake replaces the
  old one and its photo). The details page shows it in the "Counter intake" card, with **Save a copy of the photo** (Toolkit
  `FileSaver`), because the photo itself is in the app's private folder.
* Retention: at start-up, records older than the keep-days setting and their photos are deleted, and photos that belong to no
  record are deleted after one day.
*Windows*: no camera flow → **Choose a photo file** (`MediaPicker.PickPhotosAsync`, one photo), same resize/quality options.
GPS works when Windows location is on; otherwise the message says why and the record is saved without a location.

### UC3 Dispatch bag (continuous scanning)

Dashboard → **Dispatch bag** → **Scan** (`scanner?purpose=bag`). Each scan is checked by `DispatchBagService` in this order:
not a tracking number → refused (no API call); already in the bag → refused as duplicate; bag full → refused; unknown to the API
(404) → refused as unknown; otherwise added with city and weight. Green flash + short vibration for added, red flash + long
vibration for refused, and the counter ("Bag 7 of 20", coloured by fill) updates live. A network error is shown, not counted
as a refusal. **Done** returns `bagChanged`; the bag page lists "In the bag" and "Rejected" in a grouped CollectionView.
**Close bag** passes the `DispatchBag` object to `bag-summary`: parcels, total weight, time, duplicates and unknown refused,
count per destination city. A new empty bag starts at once. The bag limit comes from Settings (an empty bag takes a new limit
at once).
*Windows*: same pages; scans are typed in the scanner's manual entry.

### UC4 Shipment label (barcode generation)

Details → **Print label** → `label?trackingNumber=…`. A white label (also in the dark theme, so it scans from a screen) with the
QR code (200 × 200) and the Code 128 barcode (300 × 90) of the tracking number, the tracking number in large text, the recipient
city and the weight. Under it, **QR code for any text** draws a QR code for a typed value (drawn on this screen only, not saved),
for scanner tests with values that are not tracking numbers.
*Windows*: works the same (this is how a label on the laptop is scanned with the phone).

### UC5 CSV bulk import (file picker)

Dashboard → **Import CSV** → **Choose file**: `FilePicker` with filters per platform (Android: `text/csv`,
`text/comma-separated-values`, `application/csv`, `text/plain` because some file apps label CSV files as text; Windows: `.csv`).
Files over 1 MB are refused. `CsvShipmentParser` reads the header (the six columns in any order), handles quoted fields and a
BOM, and checks each row like the API does (tracking number format, duplicate in the file, weight 0.1–70, name/address/city
present and not too long, phone format). The preview is grouped: **Ready to import** and **Will be skipped**, each row with its
reason. **Import valid rows** sends them one by one (`POST /shipments`) with "x of y imported" and a ProgressBar; **Cancel**
stops before the next row and marks the rest "not sent". Each refusal is shown on its row: `400:` with the API's field messages,
`409:` with the API's conflict message. A Switch can stop the import at the first refusal.
Test file: [samples/shipments.csv](samples/shipments.csv) (8 rows pass the device checks, one of them already exists → 409;
6 invalid rows with different reasons; see [samples/README.md](samples/README.md)).
*Windows*: works the same.

### UC6 Nearest branch (GPS)

Dashboard → **Nearest branch**. `Resources/Raw/branches.json` holds 11 fictional ApexPost branches (Pune, Pimpri-Chinchwad,
Mumbai, Nashik), read with `FileSystem.OpenAppPackageFileAsync`. The list shows first by name, then a GPS fix sorts it with
`Location.CalculateDistance` (kilometres → metres) and the distance is shown through `DistanceConverter`. A tap shows the
branch's address, phone, opening hours, coordinates and distance, with **Open in maps** (`Map.OpenAsync`).
*Windows* (or location refused/off): the list stays sorted by name and the reason is shown.

### UC7 End-of-day report (file save)

Dashboard → **Day report**. The intake records of the chosen day (DatePicker, today by default): a summary first (number of
parcels, how many with a photo and with a location, a count per condition), then the list. **Export CSV** builds
`apexpost-intake-YYYY-MM-DD.csv` (time, tracking number, city, condition, latitude, longitude, accuracy, last-known flag, photo
yes/no, label checked, received by, notes; values with commas or quotes are quoted) and saves it with the Toolkit `FileSaver`,
which lets the user choose the folder. The saved path is shown.
*Windows*: works the same (Save As dialog).

## 8. Permissions

Asked at the moment a feature needs them (`PermissionService.RequestAsync<T>`: `CheckStatusAsync`, then `RequestAsync`), never at
start-up.

| Permission | Asked when | Android manifest | Windows |
|---|---|---|---|
| Camera | scanner page opens; Take photo | `CAMERA`, camera feature `required=false` | `webcam` capability declared; app uses manual entry / photo file (D8) |
| Location (when in use) | Mark received here; branch finder | `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION`, gps feature `required=false` | `location` capability; used when Windows location is on |
| Vibration | – (normal permission) | `VIBRATE` | – |
| Package visibility | – | `<queries>`: `IMAGE_CAPTURE` (camera app), `geo:` (maps app) | – |

Results and what the user sees:

| Result | How it is detected | Message | Action |
|---|---|---|---|
| Granted | `Granted` / `Limited` | – | the feature runs |
| Denied | not granted, and Android `ShouldShowRationale` = true | "ApexPost Branch needs … You refused it this time. … You can allow it in Settings." + the alternative | **Open settings** (`AppInfo.ShowSettingsUI`) |
| Denied permanently | not granted, and `ShouldShowRationale` = false (Don't ask again / refused twice) | "… is turned off for ApexPost Branch. Android will not ask again, so only Settings can turn it on." | **Open settings** |
| Not supported | `FeatureNotSupportedException`, or Windows for the scanner | "… is not available on this device." + the alternative | manual entry / photo file / list by name |

No feature crashes the app when refused: every page has a way to finish the job without it.

## 9. Resource dictionaries and themes

* **Split dictionaries**, merged in `App.xaml`: `Resources/Styles/Colors.xaml` (brand and status colours, the same in both
  themes), `Resources/Styles/Styles.xaml` (fixed sizes and styles), and one theme dictionary, `Resources/Themes/LightTheme.xaml`
  or `DarkTheme.xaml` (same keys, different values).
* **StaticResource for fixed values**: `SpacingSmall/Medium/Large`, `PagePadding`, `CardPadding`, `CornerRadiusCard/Input`,
  `TouchTargetMin`, `PhotoPreviewHeight`, `ScanFrameSize`, `QrCodeSize`, `BarcodeWidth/Height`, brand and status colours. They never
  change at runtime, so they are looked up once.
* **DynamicResource for theme colours** (`PageBackgroundColor`, `SurfaceColor`, `TextPrimaryColor`, `PrimaryColor`, …):
  `ThemeService` swaps the merged theme dictionary and every screen repaints.
* **Implicit styles** (TargetType only) for ContentPage, Label, Button, Entry, Editor, Picker, DatePicker, RadioButton, ProgressBar,
  Slider, Switch, Border …; **explicit styles with BasedOn**: `PrimaryButton` → `SecondaryButton` → `ChipButton` →
  `SelectedChipButton`; `SecondaryButton` → `ToolButton` → `OverlayButton`; `NavBarButton` → `NavBarButtonActive`, `ScanNavButton`;
  `CardBorder` → `RowBorder`.
* **AppThemeBinding**: `GroupHeaderBorder` background (`Light=#E7EDF5, Dark=#1C2735`) and the bottom bar's shadow opacity. It
  follows `Application.UserAppTheme`, which `ThemeService` sets, so it agrees with the chosen theme.
* **Light / Dark / System** in Settings (three RadioButtons bound to `ThemeMode`), saved with Preferences and applied at start-up.
  System sets `UserAppTheme = Unspecified` and listens to `RequestedThemeChanged`, so the app follows the device **live** when the
  phone switches between light and dark. The sign-in page keeps its quick light/dark button.

## 10. UI controls and customisation

* **Scanner overlay**: white frame over the camera, status strip at the top, bag counter (bag mode), torch button, manual entry
  and Done below. The frame turns green (✓) or red (✕) for 0.8 s after each scan (DataTriggers on `Flash`), and Android vibrates
  60 ms for accepted and 350 ms for refused (`ScanFeedback`, guarded so a device without a vibrator is fine).
* **Grouped CollectionViews with EmptyView**: CSV preview (Ready to import / Will be skipped) and the dispatch bag
  (In the bag / Rejected), with a `GroupHeaderTemplate` each.
* **New handler customisation** for a control added this week, `ProgressBar` (`Handlers/HandlerCustomizations.cs`,
  `ProgressBarHandler.Mapper.AppendToMapping`): Android bar 2.5× taller with a visible track; Windows `MinHeight` 10,
  rounded ends and a track brush. A second one, found necessary in testing: `RadioButton` (Settings → Theme) on Android gets a
  grey circle when not selected and the brand orange when selected. The Weeks 7–8 Entry and Picker customisations are unchanged.
* **New OnPlatform style**: `ToolButton`: on Android at least 48 units high, font 15, pill-shaped (one-hand use at a counter); on
  Windows 34 units, font 13, small corners (mouse).

## 11. Data on the device and privacy

* Intake records and photos stay in the app's private `AppDataDirectory` (deleted with the app); photos are saved without EXIF
  metadata (no GPS position inside the file) and deleted after the keep-days setting.
* The JWT stays in memory only (unchanged). The error log (`ApexPost.Branch-errors.log`) gets exception details only, never
  tokens, passwords, photos or locations.
* `branches.json` and `samples/shipments.csv` are fictional (phone numbers in reserved ranges).
* The personal evidence (handwritten parcel intake, recording) shows the student's real location, as the brief asks; the
  student chose to publish it in this repository.
* Clear-text HTTP is still Debug-only and limited to `10.0.2.2` (emulator) and, new, `127.0.0.1` / `localhost` for a real phone on
  USB through `adb reverse tcp:5241 tcp:5241`. The API is not opened to the network.
* The API address for a real phone can be set on the sign-in page and in Settings; it is used from the next sign-in.

## 12. API gaps

The API was not changed (the brief's rule). What it cannot do and what the app does instead:

| Need | API | App |
|---|---|---|
| Store an intake, a photo, a condition | no endpoint, no file upload | stored on the device (`IntakeStore`), shown on details and in the day report |
| Branch list with positions | no branches endpoint | `Resources/Raw/branches.json` in the app |
| Check that a scanned shipment exists | no "exists" endpoint | `GET /shipments/{tn}`; 404 = unknown |
| Bulk create | no batch endpoint | one `POST` per row, one after another, each result on its row |
| Dispatch bag / manifest | no endpoint | the bag lives in the app and goes to the summary page as an object |
| Intakes per day | no endpoint | read from the device store |
| "Shipments today" | no date filter (Weeks 7–8) | counted by the app from the list pages |

## 13. How it was checked

**Before the device tests**
* The whole app (all C# and every XAML file) was compiled with the same packages and the strict XAML settings in a separate
  check project: 0 errors, every binding compiled.
* `CsvShipmentParser` was run on `samples/shipments.csv` (8 rows pass, one of them already exists → 409; 6 invalid with six
  different reasons) and on `samples/shipments-large.csv` (150 valid rows).

**Devices used**
* Windows 11 lab VM (remote): Windows app against the live API.
* Android emulator (Pixel 7, API 36) on the VM: every use case against the live API (`-Http` mode).
* A real Android phone for the camera, GPS and personal evidence. The VM is remote, so the phone cannot reach its API; the phone
  used the sample-data build (`-p:BranchSampleData=true`, README), which has the same APX-10000001…06 as the API's development data.

**Problems found in testing and what was changed**

| # | Found on | Problem | Change |
|---|---|---|---|
| 1 | Windows | Page Appearing and list selection commands never ran: Toolkit behaviors do not take the page's BindingContext | `BindingContext="{Binding BindingContext, Source={x:Reference ThisPage}, x:DataType=ContentPage}"` on every `EventToCommandBehavior` |
| 2 | Windows | Three CsWinRT1032 warnings (collection expressions for interface types) | concrete arrays |
| 3 | Android | Crash in `ShellContentFragment.OnCreateView` when the token expired while a page was opening (session end replaced the Shell mid-navigation) | the sign-in page is shown 0.6 s later, after the pending navigation |
| 4 | Android | No back arrow on a page reached with `../route` (scanner → details) | the page gets a fresh `BackButtonBehavior` after each navigation |
| 5 | Android | Grouped lists showed empty group headers instead of the EmptyView | empty groups are left out |
| 6 | Android | RadioButtons on black boxes; unselected circles invisible in the light theme | transparent background; RadioButton handler colours the circle |
| 7 | Android | Tapping Cancel during the CSV import crashed the app: the request in flight ended with an exception that was not a cancellation | any error after Cancel ends the import as cancelled; unexpected errors end the import with a message; cancel runs on a worker thread |
| 8 | Android | GPS fix time shown in UTC; the emulator returned a 9-hour-old position as a new fix | local time; "position x h old" shown when a position is more than a minute old |
| 9 | Windows | Label page blank: ZXing's Windows renderer overflows its bitmap when a Code 128 barcode is drawn at size 0; then the barcode had no size of its own | the barcode sits in a fixed 300 × 90 box and gets its value only after it has a size |
| 10 | both | A dispatch bag's time started when the app opened | it starts with the bag's first scan |

Observed, not changed: on Windows the mouse wheel over a focused Picker (WinUI ComboBox) changes its value; on the emulator,
Medium accuracy took the position from the network provider (the emulator's default location) while `adb emu geo fix` only
moves the GPS provider.

Evidence: [docs/week9](docs/week9) (list in its README), including the 72-second recording from the phone.

## 14. Evidence and submission

* Branch `week9-branch-ops`, merged by pull request, small commits.
* Screenshots: [docs/week9](docs/week9) (list in its README).
* Sample CSV: [samples/shipments.csv](samples/shipments.csv).
* README: section "Week 9" (running on Android, what works on Windows, allowed packages, AI note).
* DECISIONS.md: the student's own work, with the signed handwritten summary photographed through the app.
