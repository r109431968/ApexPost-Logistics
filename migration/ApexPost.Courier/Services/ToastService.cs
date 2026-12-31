using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;

namespace ApexPost.Courier.Services;

/// <summary>
/// Replaces the Android-only ToastService (Android.Widget.Toast) that the Xamarin service locator found.
/// The message is a CommunityToolkit.Maui toast. The platform halves only choose how long it stays:
/// Platforms/Android/Services/ToastService.cs and Platforms/Windows/Services/ToastService.cs.
/// </summary>
public sealed partial class ToastService : IToastService
{
    public void Show(string message) =>
        MainThread.BeginInvokeOnMainThread(async () => await Toast.Make(message, GetDuration()).Show());

    private static partial ToastDuration GetDuration();
}
