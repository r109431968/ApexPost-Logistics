namespace ApexPost.Branch.AppNavigation;

/// <summary>
/// Every route of the app in one place, so XAML ({x:Static}), the route registration and GoToAsync always use the same text.
/// <list type="bullet">
/// <item>Flyout routes (absolute, "//dashboard"): the four FlyoutItems of AppShell, as in Weeks 7–8.</item>
/// <item>Page routes (Week 9): registered with Routing.RegisterRoute in AppShell and opened with a URI and query parameters,
/// for example "shipment-details?trackingNumber=APX-12345678". No page is created with a constructor parameter any more.</item>
/// </list>
/// </summary>
public static class Routes
{
    // Flyout items.
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";

    // Registered page routes (Routing.RegisterRoute).
    public const string ShipmentDetails = "shipment-details";
    public const string ShipmentEdit = "shipment-edit";
    public const string Scanner = "scanner";
    public const string Intake = "intake";
    public const string DispatchBag = "dispatch-bag";
    public const string BagSummary = "bag-summary";
    public const string Label = "label";
    public const string CsvImport = "csv-import";
    public const string BranchFinder = "branch-finder";
    public const string DayReport = "day-report";

    /// <summary>Relative route: back to the previous page.</summary>
    public const string Back = "..";

    public static string Absolute(string route) => "//" + route;

    /// <summary>Relative route that replaces the current page with <paramref name="route"/> ("../route").</summary>
    public static string Replace(string route) => "../" + route;

    /// <summary>"shipment-details?trackingNumber=APX-12345678"</summary>
    public static string Details(string trackingNumber) =>
        $"{ShipmentDetails}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(trackingNumber)}";

    /// <summary>"shipment-edit?mode=edit&amp;trackingNumber=…"</summary>
    public static string Edit(string trackingNumber) =>
        $"{ShipmentEdit}?{QueryKeys.Mode}={EditModes.Edit}&{QueryKeys.TrackingNumber}={Uri.EscapeDataString(trackingNumber)}";

    /// <summary>"shipment-edit?mode=new&amp;trackingNumber=…": the create form, tracking number already filled in (UC1).</summary>
    public static string Create(string trackingNumber) =>
        $"{ShipmentEdit}?{QueryKeys.Mode}={EditModes.New}&{QueryKeys.TrackingNumber}={Uri.EscapeDataString(trackingNumber)}";

    /// <summary>"scanner?purpose=find|intake|bag": one scanner page for three jobs.</summary>
    public static string ScannerFor(ScanPurposes purpose) => $"{Scanner}?{QueryKeys.Purpose}={purpose.ToString().ToLowerInvariant()}";

    public static string IntakeFor(string trackingNumber) =>
        $"{Intake}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(trackingNumber)}";

    public static string LabelFor(string trackingNumber) =>
        $"{Label}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(trackingNumber)}";
}

/// <summary>The names of the query parameters and of the values passed with ShellNavigationQueryParameters.</summary>
public static class QueryKeys
{
    public const string TrackingNumber = "trackingNumber";
    public const string Mode = "mode";
    public const string Purpose = "purpose";

    /// <summary>The scanned text a scanner returns to the page that opened it (GoToAsync("..", parameters)).</summary>
    public const string ScanResult = "scanResult";

    /// <summary>The DispatchBag object passed from the dispatch bag to the bag summary.</summary>
    public const string Bag = "bag";

    /// <summary>Tells the dispatch bag page that the scanner changed the bag.</summary>
    public const string BagChanged = "bagChanged";
}

public static class EditModes
{
    public const string New = "new";
    public const string Edit = "edit";
}

/// <summary>What the shared scanner page is used for (scanner?purpose=…).</summary>
public enum ScanPurposes
{
    /// <summary>UC1: open the shipment, or offer to create it.</summary>
    Find,

    /// <summary>UC2: check the label of the parcel being received, and return the value.</summary>
    Intake,

    /// <summary>UC3: scan continuously into the dispatch bag.</summary>
    Bag
}
