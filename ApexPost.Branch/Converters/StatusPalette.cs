using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>
/// The one place that turns a shipment status into its badge colour, read from Resources/Styles/Colors.xaml
/// (StatusCreatedColor, StatusInTransitColor, ...). Used by the converter, the markup extension and the StatusBadge control.
/// </summary>
public static class StatusPalette
{
    public static Color ColorFor(ShipmentStatus status)
    {
        var key = $"Status{status}Color";
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color)
            return color;

        return Colors.Gray;
    }
}
