using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class SignInPage : ContentPage
{
    public SignInPage(SignInViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    // Purely visual: Return in the user name field moves the cursor to the password field.
    private void OnUserNameCompleted(object? sender, EventArgs e) => PasswordEntry.Focus();
}
