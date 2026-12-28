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
/// Week 9 adds a third one for a control that is new this week: ProgressBar (CSV import, dispatch bag fill).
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

        // 3a) Week 9, RadioButton (Settings → Theme) → Android AppCompatRadioButton. Android draws an unselected circle in the
        //     app theme's light control colour, which disappears on the light page. A grey that shows on both themes for
        //     "not selected", the brand orange for "selected".
        RadioButtonHandler.Mapper.AppendToMapping("ApexPostRadioCircle", (handler, _) =>
        {
#if ANDROID
            if (handler.PlatformView is AndroidX.AppCompat.Widget.AppCompatRadioButton radio)
            {
                radio.ButtonTintList = new ColorStateList(
                    [[Android.Resource.Attribute.StateChecked], []],
                    [Android.Graphics.Color.Rgb(242, 140, 40).ToArgb(), Android.Graphics.Color.Rgb(138, 155, 176).ToArgb()]);
            }
#endif
        });

        // 3) Week 9, ProgressBar → Android ProgressBar (horizontal) / WinUI ProgressBar. Both native bars are thin lines by
        //    default (4 dp / 4 px) and hard to read at a counter. Make the bar taller with rounded ends and give it a visible
        //    track, so "7 of 12 imported" and the bag fill can be read at a glance. A grey with transparency works on both themes.
        ProgressBarHandler.Mapper.AppendToMapping("ApexPostThickProgressBar", (handler, _) =>
        {
#if ANDROID
            handler.PlatformView.ScaleY = 2.5f;
            handler.PlatformView.ProgressBackgroundTintList = ColorStateList.ValueOf(Android.Graphics.Color.Argb(77, 138, 155, 176));
#elif WINDOWS
            try
            {
                handler.PlatformView.MinHeight = 10;
                handler.PlatformView.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(5);
                handler.PlatformView.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    Microsoft.UI.ColorHelper.FromArgb(77, 138, 155, 176));
            }
            catch (Exception exception)
            {
                ErrorLog.Write("ProgressBarHandler customisation", exception);
            }
#endif
        });
    }

#if WINDOWS
    // A WinUI TextBox draws its own background, border and a coloured bottom line when focused. Its template takes these
    // brushes from resources, so every state is made transparent; our InputBorder draws the field instead.
    // Only brushes go into Resources. Storing a Thickness there failed with COMException 0x800F0902 (error log, 20 Dec 2026),
    // so the border width is set on the control itself, before the resources.
    private static readonly string[] TextBoxBrushKeys =
    [
        "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled",
        "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused", "TextControlBorderBrushDisabled"
    ];

    private static void RemoveTextBoxChrome(Microsoft.UI.Xaml.Controls.TextBox textBox)
    {
        var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
        textBox.Background = transparent;

        foreach (var key in TextBoxBrushKeys)
            textBox.Resources[key] = transparent;
    }
#endif
}
