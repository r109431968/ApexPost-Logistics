using ApexPost.Branch.Converters;
using ApexPost.Branch.Models;
using Microsoft.Maui.Controls.Xaml;

namespace ApexPost.Branch.Markup;

/// <summary>
/// Our own markup extension: <c>{markup:StatusColor Delivered}</c> gives the colour of a shipment status straight in XAML,
/// without a binding. Used for the coloured dots of the status filter chips and the dashboard cards.
/// The status name is the content property, so it can be written without "Status=".
/// </summary>
[ContentProperty(nameof(Status))]
[AcceptEmptyServiceProvider]
public sealed class StatusColorExtension : IMarkupExtension<Color>
{
    public ShipmentStatus Status { get; set; }

    public Color ProvideValue(IServiceProvider serviceProvider) => StatusPalette.ColorFor(Status);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
