namespace ApexPost.Branch.Controls;

/// <summary>The two sections of the details page.</summary>
public enum DetailsSection
{
    Overview,
    ScanHistory
}

/// <summary>
/// Header with two buttons (Stage 2). It raises <see cref="SectionSelected"/>; the details page then puts the matching
/// ContentView in its content host. <see cref="SelectedSection"/> (a BindableProperty) highlights the current button.
/// </summary>
public partial class SectionSwitcher : ContentView
{
    public static readonly BindableProperty SelectedSectionProperty = BindableProperty.Create(
        nameof(SelectedSection),
        typeof(DetailsSection),
        typeof(SectionSwitcher),
        DetailsSection.Overview,
        propertyChanged: (bindable, _, _) => ((SectionSwitcher)bindable).ShowSelection());

    public SectionSwitcher()
    {
        InitializeComponent();
        ShowSelection();
    }

    public event EventHandler<DetailsSection>? SectionSelected;

    public DetailsSection SelectedSection
    {
        get => (DetailsSection)GetValue(SelectedSectionProperty);
        set => SetValue(SelectedSectionProperty, value);
    }

    private void OnOverviewClicked(object? sender, EventArgs e) => Select(DetailsSection.Overview);

    private void OnScanHistoryClicked(object? sender, EventArgs e) => Select(DetailsSection.ScanHistory);

    private void Select(DetailsSection section)
    {
        if (section == SelectedSection)
            return;
        SelectedSection = section;
        SectionSelected?.Invoke(this, section);
    }

    // Purely visual: the selected button is filled, the other one is transparent.
    private void ShowSelection()
    {
        Paint(OverviewButton, SelectedSection == DetailsSection.Overview);
        Paint(ScanHistoryButton, SelectedSection == DetailsSection.ScanHistory);
    }

    private static void Paint(Button button, bool selected)
    {
        if (selected)
        {
            button.SetDynamicResource(VisualElement.BackgroundColorProperty, "PrimaryColor");
            button.SetDynamicResource(Button.TextColorProperty, "OnPrimaryColor");
        }
        else
        {
            button.BackgroundColor = Colors.Transparent;
            button.SetDynamicResource(Button.TextColorProperty, "TextPrimaryColor");
        }
    }
}
