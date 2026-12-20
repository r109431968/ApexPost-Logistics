namespace ApexPost.Branch.AppNavigation;

/// <summary>
/// The Shell routes. They are the Route values of the FlyoutItems in AppShell.xaml (used there with {x:Static}), so the
/// absolute routes used in code (//shipments) always match the flyout exactly.
/// </summary>
public static class Routes
{
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";

    /// <summary>"shipments" becomes "//shipments": an absolute route that replaces the navigation stack.</summary>
    public static string Absolute(string route) => "//" + route;
}
