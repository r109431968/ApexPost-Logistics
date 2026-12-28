using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in DayReportViewModel.</summary>
public partial class DayReportPage : ContentPage
{
    public DayReportPage(DayReportViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
