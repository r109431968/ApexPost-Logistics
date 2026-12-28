using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

// Our own value converters (IValueConverter), used as {Binding …, Converter={StaticResource …}}. Week 9 also uses converters
// from CommunityToolkit.Maui (IsStringNotNullOrWhiteSpaceConverter, InvertedBoolConverter, …), declared in App.xaml.

/// <summary>Shipment status → its colour (the same palette as the status badges).</summary>
public sealed class StatusToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ShipmentStatus status ? StatusPalette.ColorFor(status) : Colors.Gray;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Any enum → words: OutForDelivery → "Out for delivery".</summary>
public sealed class EnumToTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum enumValue ? DisplayText.For(enumValue) : "";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>UTC time from the API → the device's local time (then shown with StringFormat).</summary>
public sealed class UtcToLocalTimeConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DateTimeOffset time => time.ToLocalTime().DateTime,
        DateTime time => time.ToLocalTime(),
        _ => null
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Photo path on the device → ImageSource. A missing path or a deleted file shows the placeholder image instead of an empty box.
/// </summary>
public sealed class PhotoPathToImageSourceConverter : IValueConverter
{
    public const string Placeholder = "photo_placeholder.png";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string path && path.Length > 0 && File.Exists(path)
            ? ImageSource.FromFile(path)
            : ImageSource.FromFile(Placeholder);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>A position → "18.5204° N, 73.8567° E" (4 decimals ≈ 11 m). The parameter can set the number of decimals.</summary>
public sealed class CoordinatesConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Location location)
            return "No location";
        var decimals = parameter is string text && int.TryParse(text, out var d) ? Math.Clamp(d, 0, 6) : 4;
        var format = "F" + decimals;
        var latitude = Math.Abs(location.Latitude).ToString(format, culture);
        var longitude = Math.Abs(location.Longitude).ToString(format, culture);
        return $"{latitude}° {(location.Latitude >= 0 ? "N" : "S")}, {longitude}° {(location.Longitude >= 0 ? "E" : "W")}";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Metres → "850 m" below 1 km, "2.4 km" below 100 km, "125 km" above.</summary>
public sealed class DistanceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double metres || double.IsNaN(metres))
            return "";
        return metres switch
        {
            < 1000 => $"{Math.Round(metres / 10) * 10:0} m",
            < 100_000 => $"{(metres / 1000).ToString("0.0", culture)} km",
            _ => $"{metres / 1000:0} km"
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>CSV row state → colour: green created, red invalid or refused, blue importing, grey waiting or skipped.</summary>
public sealed class CsvRowStateToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        CsvRowState.Created => StatusPalette.ColorFor(ShipmentStatus.Delivered),
        CsvRowState.Invalid or CsvRowState.Failed => StatusPalette.ColorFor(ShipmentStatus.Failed),
        CsvRowState.Importing => StatusPalette.ColorFor(ShipmentStatus.PickedUp),
        CsvRowState.Skipped => StatusPalette.ColorFor(ShipmentStatus.InTransit),
        _ => StatusPalette.ColorFor(ShipmentStatus.Created)
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// How full the dispatch bag is (items ÷ limit, 0–1) → green, then amber from 80 %, then red when the bag is full.
/// </summary>
public sealed class BagFillToColorConverter : IValueConverter
{
    public const double WarningFrom = 0.8;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        double fill when fill >= 1 => StatusPalette.ColorFor(ShipmentStatus.Failed),
        double fill when fill >= WarningFrom => StatusPalette.ColorFor(ShipmentStatus.InTransit),
        _ => StatusPalette.ColorFor(ShipmentStatus.Delivered)
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
