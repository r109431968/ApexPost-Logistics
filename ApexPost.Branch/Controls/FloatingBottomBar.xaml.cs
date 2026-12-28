using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The floating bottom bar of the main pages (Stage 4). <see cref="ActiveRoute"/> is a BindableProperty: the matching button
/// is highlighted, and tapping it does nothing (no second navigation to the page you are on). The other buttons use the same
/// absolute Shell routes as the flyout, so the bar and the flyout always agree. Each page has its own bar instance and sets
/// ActiveRoute in its XAML; a page that is not on the bar (New shipment) leaves it empty, so nothing is highlighted.
/// The Scan button (Week 9) is an action, not a page, so it is never highlighted.
/// </summary>
public partial class FloatingBottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty = BindableProperty.Create(
        nameof(ActiveRoute),
        typeof(string),
        typeof(FloatingBottomBar),
        string.Empty,
        propertyChanged: (bindable, _, _) => ((FloatingBottomBar)bindable).UpdateSelectedButton());

    public FloatingBottomBar()
    {
        InitializeComponent();
        UpdateSelectedButton();
    }

    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }

    private async void OnDashboardClicked(object? sender, EventArgs e) => await NavigateToAsync(Routes.Dashboard);

    private async void OnShipmentsClicked(object? sender, EventArgs e) => await NavigateToAsync(Routes.Shipments);

    private async void OnSettingsClicked(object? sender, EventArgs e) => await NavigateToAsync(Routes.Settings);

    /// <summary>The global Scan action: a relative push of the shared scanner route, from any main page.</summary>
    private async void OnScanClicked(object? sender, EventArgs e)
    {
        if (Shell.Current is null)
            return;
        try
        {
            await Shell.Current.GoToAsync(Routes.ScannerFor(ScanPurposes.Find));
        }
        catch (Exception exception)
        {
            ErrorLog.Write("Bottom bar scan", exception);
        }
    }

    private async Task NavigateToAsync(string route)
    {
        // Already on this page: do not navigate again.
        if (string.Equals(route, ActiveRoute, StringComparison.Ordinal) || Shell.Current is null)
            return;

        try
        {
            await Shell.Current.GoToAsync($"//{route}");
        }
        catch (Exception exception)
        {
            ErrorLog.Write("Bottom bar navigation", exception);
        }
    }

    // Purely visual: the active page's button gets the NavBarButtonActive style (highlight colour of the current theme).
    // Switching the style, not setting a colour in code, keeps the theme's DynamicResource in charge of the colour.
    private void UpdateSelectedButton()
    {
        Highlight(DashboardButton, Routes.Dashboard);
        Highlight(ShipmentsButton, Routes.Shipments);
        Highlight(SettingsButton, Routes.Settings);
    }

    private void Highlight(Button button, string route)
    {
        var isActive = string.Equals(route, ActiveRoute, StringComparison.Ordinal);
        if (AppStyles.Find(isActive ? "NavBarButtonActive" : "NavBarButton") is { } style)
            button.Style = style;

        SemanticProperties.SetDescription(button, isActive ? $"{button.Text}, current page" : button.Text);
    }
}
