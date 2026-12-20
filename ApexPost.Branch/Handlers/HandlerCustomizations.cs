using ApexPost.Branch.Services;
using Microsoft.Maui.Handlers;
#if ANDROID
using Android.Content.Res;
#endif

namespace ApexPost.Branch.Handlers;

/// <summary>
/// Handler customisations through the handler mappers (Part 4). A MAUI control (Entry, Picker) is drawn by its handler on a
/// native view: Entry → EntryHandler → Android AppCompatEditText / WinUI TextBox; Picker → PickerHandler → Android
/// MauiPicker (an EditText) / WinUI ComboBox. The mappers below change those native views for every Entry and Picker in the app.
/// Platform code is behind #if, so each platform compiles only its own part.
/// </summary>
public static class HandlerCustomizations
{
    public static void Apply()
    {
        // 1) AppendToMapping adds a new step after MAUI's own mapping: remove the native underline (Android) and the native
        //    border (Windows) of every Entry. Our rounded InputBorder style draws the field instead, the same on both platforms.
        EntryHandler.Mapper.AppendToMapping("ApexPostBorderlessEntry", (handler, _) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
            // A cosmetic change must never stop the app: if WinUI refuses it, the field keeps its normal look.
            try
            {
                RemoveTextBoxChrome(handler.PlatformView);
            }
            catch (Exception exception)
            {
                ErrorLog.Write("EntryHandler customisation", exception);
            }
#endif
        });

        // 2) ModifyMapping wraps MAUI's existing "Background" mapping of the Picker: run MAUI's code first, then take away the
        //    Android underline and the WinUI ComboBox border, so a Picker matches the Entries on the same form.
        PickerHandler.Mapper.ModifyMapping(nameof(IView.Background), (handler, view, original) =>
        {
            original?.Invoke(handler, view);
#if ANDROID
            handler.PlatformView.BackgroundTintList = ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
            try
            {
                handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            }
            catch (Exception exception)
            {
                ErrorLog.Write("PickerHandler customisation", exception);
            }
#endif
        });
    }

#if WINDOWS
    // A WinUI TextBox draws its own border and a coloured bottom line when focused. Its template takes these from resources,
    // so the focused and hover states are made transparent too.
    private static void RemoveTextBoxChrome(Microsoft.UI.Xaml.Controls.TextBox textBox)
    {
        var none = new Microsoft.UI.Xaml.Thickness(0);
        var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);

        textBox.BorderThickness = none;
        textBox.Resources["TextControlBorderThemeThickness"] = none;
        textBox.Resources["TextControlBorderThemeThicknessFocused"] = none;
        textBox.Resources["TextControlBackgroundPointerOver"] = transparent;
        textBox.Resources["TextControlBackgroundFocused"] = transparent;
        textBox.Resources["TextControlBorderBrushPointerOver"] = transparent;
        textBox.Resources["TextControlBorderBrushFocused"] = transparent;
    }
#endif
}
