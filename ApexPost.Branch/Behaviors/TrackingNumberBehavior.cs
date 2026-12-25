using ApexPost.Branch.Models;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Custom behavior for an Entry that holds a tracking number (Week 9, Part C):
/// <list type="bullet">
/// <item>upper-cases what is typed ("apx-1" → "APX-1");</item>
/// <item>accepts only text on the way to "APX-" followed by 8 digits: any other key press is undone;</item>
/// <item>marks the field invalid (red text, <see cref="IsValid"/> = false) until the number is complete.</item>
/// </list>
/// The ViewModel still checks the value before using it; the behavior only stops mistakes while typing.
/// </summary>
public sealed class TrackingNumberBehavior : Behavior<Entry>
{
    public static readonly BindableProperty IsValidProperty =
        BindableProperty.Create(nameof(IsValid), typeof(bool), typeof(TrackingNumberBehavior), false, BindingMode.OneWayToSource);

    private bool _updating;

    public bool IsValid
    {
        get => (bool)GetValue(IsValidProperty);
        set => SetValue(IsValidProperty, value);
    }

    protected override void OnAttachedTo(Entry entry)
    {
        base.OnAttachedTo(entry);
        entry.Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeCharacter);
        entry.MaxLength = TrackingNumbers.Example.Length;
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
        if (_updating || sender is not Entry entry)
            return;

        var upper = (e.NewTextValue ?? "").ToUpperInvariant();
        var accepted = TrackingNumbers.IsValidPrefix(upper) ? upper : (e.OldTextValue ?? "").ToUpperInvariant();
        if (accepted != e.NewTextValue)
        {
            _updating = true;
            entry.Text = accepted;
            _updating = false;
        }
        Mark(entry, accepted);
    }

    private void Mark(Entry entry, string? text)
    {
        IsValid = TrackingNumbers.IsValid(text);
        var showInvalid = !string.IsNullOrEmpty(text) && !IsValid;
        entry.SetDynamicResource(Entry.TextColorProperty, showInvalid ? "DangerColor" : "TextPrimaryColor");
        SemanticProperties.SetHint(entry, showInvalid ? $"Not complete yet: {TrackingNumbers.Example}" : "");
    }
}
