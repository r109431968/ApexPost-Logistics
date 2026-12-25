using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in CsvImportViewModel.</summary>
public partial class CsvImportPage : ContentPage
{
    public CsvImportPage(CsvImportViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
