using ApexPost.Branch.Converters;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

/// <summary>
/// A ContentView with one BindableProperty, <see cref="Status"/>. When the bound status changes, the badge repaints itself
/// (purely visual code, so it lives here and not in a ViewModel).
/// </summary>
public partial class StatusBadge : ContentView
{
    public static readonly BindableProperty StatusProperty = BindableProperty.Create(
        nameof(Status),
        typeof(ShipmentStatus),
        typeof(StatusBadge),
        ShipmentStatus.Created,
        propertyChanged: (bindable, _, _) => ((StatusBadge)bindable).ShowStatus());

    public StatusBadge()
    {
        InitializeComponent();
        ShowStatus();
    }

    public ShipmentStatus Status
    {
        get => (ShipmentStatus)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    private void ShowStatus()
    {
        var text = DisplayText.For(Status);
        BadgeBorder.BackgroundColor = StatusPalette.ColorFor(Status);
        BadgeLabel.Text = text;
        SemanticProperties.SetDescription(this, $"Status: {text}");
    }
}
