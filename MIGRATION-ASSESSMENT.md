# ApexPost Courier: migration assessment (Xamarin.Forms 5 → .NET MAUI 10)

Week 10, Parts D–F. This file was written **before any Courier code was changed**: the assessment (D-1 to D-4) is based only
on reading the legacy code and project files, because the legacy solution can't be built with Visual Studio 2026 or the
.NET 10 SDK (the Xamarin workloads are gone). The later sections (E and F) are added as the migration goes on.

**Why migrate.** Microsoft ended support for all Xamarin SDKs on 1 May 2024, and Google Play requires a newer Android target
(API 36) than Xamarin.Android can build. The app can't be updated on Google Play until it runs on .NET MAUI.

**Where things are.**

| Folder | What it is |
|---|---|
| `legacy/apexpost-courier-legacy/` | The trainer's legacy app, copied unchanged (baseline commit `f945f03`, "ApexPost Courier 1.4.2") |
| branch `week10-ua-automated` | The .NET Upgrade Assistant result (Part E-1 to E-3) |
| `migration/ApexPost.Courier/` | The manual .NET MAUI 10 single-project conversion (Part E-4 onwards) |

The repository already has a Week 4 `ApexPost.Courier` MAUI app at the root (the offline scan app). The migrated app keeps the
project name `ApexPost.Courier` that the brief asks for, so it lives in its own folder and solution
(`migration/ApexPost.Courier.Migration.slnx`) and is not added to `ApexPost.slnx`.

All commands below are run from the repository root.

---

## D-1 Inventory

### Projects

| Project | Target framework | Project format | Output | Contents |
|---|---|---|---|---|
| `ApexPost.Courier` | `netstandard2.0` | SDK-style (`<Project Sdk="Microsoft.NET.Sdk">`) | Class library | 2 pages, 3 view models, model, converter, 3 service interfaces, `DeliveryStore`, `Messages`, embedded `Data/deliveries.json` |
| `ApexPost.Courier.Android` | `MonoAndroid` `v13.0` (`TargetFrameworkVersion`) | **Old (non-SDK) MSBuild format**: `ToolsVersion="15.0"`, `ProjectTypeGuids`, an explicit `<Compile Include>` for every file, `Xamarin.Android.CSharp.targets` import | Android app (`AndroidApplication=True`) | `MainActivity` (`FormsAppCompatActivity`), 3 `DependencyService` implementations, `AndroidManifest.xml`, `styles.xml`, `colors.xml`, 3 `mipmap` icons, `Resource.designer.cs` |

The solution file `ApexPost.Courier.sln` has these two projects. There is no iOS project, so the move is **two projects → one**
(the brief's "three projects" applies to apps that also had an iOS head).

App identity (from `Properties/AndroidManifest.xml`): package `com.apexpost.courier`, `versionCode` 12, `versionName` 1.4.2,
`minSdkVersion` 21, `targetSdkVersion` 33.

### Counts

| What | Count | Where | Command |
|---|---|---|---|
| C# and XAML files (without the generated `Resource.designer.cs`) | 21 files, 678 lines | both projects | `git ls-files legacy/apexpost-courier-legacy \| grep -E '\.(cs\|xaml)$' \| grep -v Resource.designer \| xargs wc -l` |
| Pages | **2** | `DeliveriesPage.xaml`, `DeliveryDetailsPage.xaml` | `git grep -l "<ContentPage" -- legacy/apexpost-courier-legacy` |
| View models | **3** (1 base + 2) | `BaseViewModel`, `DeliveriesViewModel`, `DeliveryDetailsViewModel` | `git grep -c "class .*ViewModel" -- legacy/apexpost-courier-legacy` |
| `DependencyService.Get` calls | **3** | `DeliveriesViewModel.cs` (1), `DeliveryDetailsViewModel.cs` (2) | `git grep -c "DependencyService.Get" -- legacy/apexpost-courier-legacy` |
| `[assembly: Dependency]` registrations | **3** | the 3 files in `ApexPost.Courier.Android/Services/` | `git grep -c "assembly: Xamarin.Forms.Dependency" -- legacy/apexpost-courier-legacy` |
| `MessagingCenter` calls | **2** (1 `Subscribe`, 1 `Send`, **no** `Unsubscribe`) | `DeliveriesViewModel.cs:35`, `DeliveryDetailsViewModel.cs:20` | `git grep -n "MessagingCenter\." -- legacy/apexpost-courier-legacy` |

Two leaks found while counting, fixed in the migration: the `MessagingCenter.Subscribe` in `DeliveriesViewModel` is never
removed, and neither is the `Connectivity.ConnectivityChanged` handler added in its constructor (`DeliveriesViewModel.cs:50`).

---

## D-2 Dependency audit

| Package | Version | Status in .NET MAUI | What I'll do | Risk | Reason |
|---|---|---|---|---|---|
| Xamarin.Forms | 5.0.0.2662 | **Replace with** Microsoft.Maui.Controls 10.0.130 | Same version as the Branch app | High | Every page, the app class, navigation and the Android start-up change |
| Xamarin.Essentials | 1.8.1 | **Built in** (part of .NET MAUI) | Remove the package; use `Microsoft.Maui.Networking`, `.Storage`, `.Devices`, `.ApplicationModel.DataTransfer` | Low | Same APIs (`Connectivity`, `FileSystem`, `Share`, `DeviceInfo`), only the namespaces change |
| Xamarin.CommunityToolkit | 2.0.6 | **Replace with** CommunityToolkit.Maui 16.0.0, plus CommunityToolkit.Mvvm 8.4.2 | Toolkit toast, `InvertedBoolConverter`; MVVM toolkit for commands and `WeakReferenceMessenger` | Medium | New XAML namespace; the `ItemTapped` converter has no place once `ListView` becomes `CollectionView`; toast API differs |
| Newtonsoft.Json | 13.0.3 | Runs on .NET 10, but **remove** | Use `System.Text.Json`, which is built into .NET 10 | Low | Only one model (`Delivery`, 7 attributes) and one `DeserializeObject` call |
| Acr.UserDialogs | 7.2.0.564 | **No version on the Week 10 allowed list** (using any version would need the trainer's approval) | **Remove**: the loading dialog becomes the `RefreshView` spinner bound to `IsBusy` | Medium | Small change in look (no modal "Loading…" box); `UserDialogs.Init` in `MainActivity` also goes |
| Mono.Android and the `System.*` framework references | (framework) | **Built in** to `net10.0-android` | Remove the `<Reference>` items | Low | The SDK-style MAUI project references them implicitly |

---

## D-3 Breaking changes

"Lines" is the number of lines in that file that use the API (`git grep -c "<pattern>" -- legacy/apexpost-courier-legacy`).

| # | Old API (Xamarin.Forms) | File: lines | .NET MAUI replacement | Who should fix it |
|---|---|---|---|---|
| 1 | XAML namespace `http://xamarin.com/schemas/2014/forms` | `App.xaml`: 1, `DeliveriesPage.xaml`: 1, `DeliveryDetailsPage.xaml`: 1 | `http://schemas.microsoft.com/dotnet/2021/maui` | Upgrade Assistant |
| 2 | `using Xamarin.Forms;`, `using Xamarin.Forms.Xaml;`, `using Xamarin.Essentials;` | 7 C# files, 9 lines (`App.xaml.cs`: 2, `DeliveriesViewModel.cs`: 2, `StatusToColorConverter.cs`, `DeliveryDetailsViewModel.cs`, both page code-behinds, `FileShareService.cs`: 1 each) | `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Xaml`, `Microsoft.Maui.*` (mostly implicit global usings) | Upgrade Assistant |
| 3 | `Device.BeginInvokeOnMainThread` | `DeliveriesViewModel.cs`: 2 | `MainThread.BeginInvokeOnMainThread`, or nothing where the code is already on the UI thread after `await` | Me (obsolete in MAUI; the tool leaves it) |
| 4 | `Device.StartTimer` | `DeliveriesViewModel.cs`: 1 | `IDispatcher.CreateTimer()` with `Tick`, stopped in `OnDisappearing` | Me |
| 5 | `Device.RuntimePlatform == Device.iOS` | `DeliveriesPage.xaml.cs`: 1 | `DeviceInfo.Platform == DevicePlatform.iOS`; the iOS padding hack can go (MAUI handles the safe area) | Me |
| 6 | `Color.FromHex` | `StatusToColorConverter.cs`: 3 | `Color.FromArgb` | Me (obsolete; still compiles with CS0618 warnings) |
| 7 | `RelativeLayout` with `ConstraintExpression` | `DeliveriesPage.xaml`: 1 element, 8 constraint lines | `Grid` with 2 columns and 2 rows | Me (only in `Microsoft.Maui.Controls.Compatibility`) |
| 8 | `Frame` (and the `CardFrame` style with `TargetType="Frame"`) | `DeliveriesPage.xaml`: 2, `DeliveryDetailsPage.xaml`: 2, `App.xaml`: 1 style | `Border` with `StrokeShape="RoundRectangle 10"` and a `Shadow` | Me (`Frame` is obsolete in .NET MAUI 9+) |
| 9 | `ListView` + `ViewCell` + `IsPullToRefreshEnabled` + `ItemTapped` behavior | `DeliveriesPage.xaml`: 3 `ListView` lines, 1 `ViewCell`, 1 pull-to-refresh, 1 `EventToCommandBehavior` | `CollectionView` inside a `RefreshView`; a `TapGestureRecognizer` with `CommandParameter` per row | Me (`ListView` and cells are obsolete in .NET 10) |
| 10 | `Application.MainPage` and `Application.Current.MainPage.Navigation` | `App.xaml.cs`: 1, `DeliveriesViewModel.cs`: 1, `DeliveryDetailsViewModel.cs`: 1 | `CreateWindow(...)` returning a `Window` with `AppShell`; Shell routes for navigation, behind a navigation service | Me |
| 11 | `MessagingCenter` (+ the `Messages` constants class) | `Messages.cs`: 1, `DeliveriesViewModel.cs`: 1, `DeliveryDetailsViewModel.cs`: 1 | `WeakReferenceMessenger` from CommunityToolkit.Mvvm with a `DeliveryCompletedMessage`; unregister when the page closes | Me (`MessagingCenter` is not public in .NET 10) |
| 12 | `*AndExpand` layout options | `DeliveriesPage.xaml`: 4, `DeliveryDetailsPage.xaml`: 3 | `Fill`/`Center`/`Start` inside a `Grid` (MAUI's `StackLayout` ignores "AndExpand") | Me |
| 13 | `FormsAppCompatActivity`, `Forms.Init`, `Xamarin.Essentials.Platform.Init`, `LoadApplication`, `UserDialogs.Init` | `MainActivity.cs`: 1 + 4 | `MauiAppCompatActivity`; start-up moves to `MauiProgram.CreateMauiApp()` | Upgrade Assistant changes the base class; I remove the old init calls |
| 14 | `DependencyService.Get<T>()` and `[assembly: Xamarin.Forms.Dependency]` | VMs: 3 calls; Android services: 3 attributes | Register in `MauiProgram` and inject through constructors | Me (Part F) |
| 15 | Xamarin.CommunityToolkit XAML (`xmlns:xct`, `ItemTappedEventArgsConverter`, `InvertedBoolConverter`, `EventToCommandBehavior`) | `DeliveriesPage.xaml`: 1 namespace + 3 uses | `http://schemas.microsoft.com/dotnet/2022/maui/toolkit`; `InvertedBoolConverter`; tap gesture instead of the `ItemTapped` converter | Upgrade Assistant may swap the package; I fix the XAML |
| 16 | `Acr.UserDialogs` `ShowLoading`/`HideLoading` | `DeliveriesViewModel.cs`: 3 lines | `RefreshView.IsRefreshing` bound to `IsBusy` | Me |
| 17 | `Newtonsoft.Json` `[JsonProperty]` and `JsonConvert` | `Delivery.cs`: 7, `DeliveryStore.cs`: 1 | `System.Text.Json` with `JsonSerializerOptions` (camelCase, web defaults) | Me |
| 18 | Android head files: `mipmap` icons, `styles.xml` `MainTheme`, `Resource.designer.cs`, `AssemblyInfo.cs` | `ApexPost.Courier.Android/` | `MauiIcon`, `MauiSplashScreen`, MAUI's built-in theme; version moves to `ApplicationDisplayVersion`/`ApplicationVersion` | Me (manual route); the tool keeps a separate Android project |
| 19 | `targetSdkVersion 33`, package in the manifest | `AndroidManifest.xml`: 1 | `ApplicationId` and the `net10.0-android` target (API 36) in the project file | Me |

---

## D-4 Framework mapping

| Xamarin.Forms | .NET MAUI |
|---|---|
| XAML namespace `http://xamarin.com/schemas/2014/forms` | `http://schemas.microsoft.com/dotnet/2021/maui` |
| `xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"` | Unchanged |
| `xmlns:xct="http://xamarin.com/schemas/2020/toolkit"` | `xmlns:toolkit="http://schemas.microsoft.com/dotnet/2022/maui/toolkit"` |
| `using Xamarin.Forms;` | `using Microsoft.Maui.Controls;` (implicit global using) |
| `using Xamarin.Forms.Xaml;` | `using Microsoft.Maui.Controls.Xaml;` |
| `using Xamarin.Essentials;` | `Microsoft.Maui.Networking` (`Connectivity`), `Microsoft.Maui.Storage` (`FileSystem`), `Microsoft.Maui.ApplicationModel` (`MainThread`), `Microsoft.Maui.ApplicationModel.DataTransfer` (`Share`), `Microsoft.Maui.Devices` (`DeviceInfo`) |
| `Device.BeginInvokeOnMainThread` / `Device.StartTimer` / `Device.RuntimePlatform` | `MainThread.BeginInvokeOnMainThread` / `IDispatcher.CreateTimer` / `DeviceInfo.Platform` |
| `DependencyService.Get<T>()` + `[assembly: Dependency]` | `builder.Services.AddSingleton<IToastService, ToastService>()` in `MauiProgram` + constructor injection |
| `MessagingCenter.Send` / `Subscribe` | `WeakReferenceMessenger.Default.Send(new DeliveryCompletedMessage(...))` / `Register<...>` and `UnregisterAll` |
| `Application.MainPage = new NavigationPage(...)` | `protected override Window CreateWindow(IActivationState? state) => new(new AppShell())` |
| `FormsAppCompatActivity` + `LoadApplication(new App())` | `MauiAppCompatActivity` + `MauiProgram.CreateMauiApp()` |
| `Frame` / `RelativeLayout` / `ListView` + `ViewCell` | `Border` / `Grid` / `CollectionView` + `DataTemplate` |
| Project structure: `ApexPost.Courier` (netstandard2.0) + `ApexPost.Courier.Android` (old format) | **One** SDK-style project `ApexPost.Courier` (`net10.0-android;net10.0-windows10.0.19041.0`, `UseMaui=true`) with `Platforms/Android` and `Platforms/Windows` |
| Android resources (`mipmap`, `styles.xml`) | `Resources/AppIcon`, `Resources/Splash`, `Resources/Fonts`, `Resources/Images` as `MauiIcon`, `MauiSplashScreen`, `MauiFont`, `MauiImage` |

---

## E-2 What the Upgrade Assistant changed

*Filled in after the tool runs on the `week10-ua-automated` branch.*

## E-3 What it left for me

*Filled in from `docs/week10/build-automated.txt`.*

## E-4 Automated vs manual

*Filled in after the manual project is written.*

## E-5 Namespaces and old APIs

*Filled in at the end of the migration.*

## F-1 DependencyService removed

*Filled in at the end of the migration.*
