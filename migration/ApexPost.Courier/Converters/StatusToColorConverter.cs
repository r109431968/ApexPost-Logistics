using System.Globalization;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Converters;

/// <summary>Delivery status → badge colour. The legacy FromHex calls (obsolete in .NET MAUI) became Color.FromArgb.</summary>
public sealed class StatusToColorConverter : IValueConverter
{
    private static readonly Color Delivered = Color.FromArgb("#2E7D32");
    private static readonly Color Failed = Color.FromArgb("#C62828");
    private static readonly Color Pending = Color.FromArgb("#F2A900");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string) switch
    {
        DeliveryStatus.Delivered => Delivered,
        DeliveryStatus.Failed => Failed,
        _ => Pending,
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("The status badge is display-only.");
}
