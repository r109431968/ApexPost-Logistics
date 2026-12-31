using Android.App;
using Android.Content.PM;

namespace ApexPost.Courier;

// Was FormsAppCompatActivity with OnCreate calling Xamarin Essentials Platform.Init, UserDialogs.Init, Forms.Init and
// LoadApplication, plus an OnRequestPermissionsResult override for Essentials. MauiAppCompatActivity does all of that, and the
// app itself starts in MauiProgram.CreateMauiApp(). Theme: the MAUI splash theme replaces the old MainTheme in styles.xml.
[Activity(Label = "ApexPost Courier",
          Theme = "@style/Maui.SplashTheme",
          MainLauncher = true,
          LaunchMode = LaunchMode.SingleTop,
          ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout
                                 | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
}
