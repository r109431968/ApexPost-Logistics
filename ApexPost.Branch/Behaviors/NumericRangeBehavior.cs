using System.Globalization;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Second custom behavior (Week 9, Part C): marks a number Entry invalid while its text is not a number between
/// <see cref="Minimum"/> and <see cref="Maximum"/> (used for the weight, 0.1–70 kg, the API's range). Both "2.5" and the
/// phone's own decimal separator ("2,5") are accepted, like the ViewModel does.
/// </summary>
public sealed class NumericRangeBehavior : Behavior<Entry>
{
    public static readonly BindableProperty MinimumProperty =
        BindableProperty.Create(nameof(Minimum), typeof(double), typeof(NumericRangeBehavior), double.MinValue);

    public static readonly BindableProperty MaximumProperty =
        BindableProperty.Create(nameof(Maximum), typeof(double), typeof(NumericRangeBehavior), double.MaxValue);

    public static readonly BindableProperty IsValidProperty =
        BindableProperty.Create(nameof(IsValid), typeof(bool), typeof(NumericRangeBehavior), false, BindingMode.OneWayToSource);

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public bool IsValid
    {
        get => (bool)GetValue(IsValidProperty);
        set => SetValue(IsValidProperty, value);
    }

    protected override void OnAttachedTo(Entry entry)
    {
        base.OnAttachedTo(entry);
        entry.TextChanged += OnTextChanged;
        Mark(entry, entry.Text);
    }

    protected override void OnDetachingFrom(Entry entry)
    {
        entry.TextChanged -= OnTextChanged;
        base.OnDetachingFrom(entry);
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is Entry entry)
            Mark(entry, e.NewTextValue);
    }

    private void Mark(Entry entry, string? text)
    {
        var value = (text ?? "").Trim();
        IsValid = (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var number)
                   || double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                  && number >= Minimum && number <= Maximum;
        var showInvalid = value.Length > 0 && !IsValid;
        entry.SetDynamicResource(Entry.TextColorProperty, showInvalid ? "DangerColor" : "TextPrimaryColor");
        SemanticProperties.SetHint(entry, showInvalid ? $"Enter a number from {Minimum} to {Maximum}" : "");
    }
}
