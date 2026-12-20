using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Sign-in. The Sign in command can only run when both fields are filled (CanExecute), and never twice at once. On success the
/// session starts and the app replaces the window root with AppShell. 401 shows "Wrong user name or password", 429 "Too many
/// attempts", a network error "Can't reach the server" with a Try again button.
/// </summary>
public sealed class SignInViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly ThemeService _theme;
    private string _userName = "";
    private string _password = "";
    private string? _notice;

    public SignInViewModel(IShipmentDataService data, AppSession session, ThemeService theme, string? notice)
        : base(session)
    {
        _data = data;
        _theme = theme;
        _notice = notice;
        SignInCommand = new AsyncRelayCommand(SignInAsync, CanSignIn);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
    }

    public AsyncRelayCommand SignInCommand { get; }

    public RelayCommand ToggleThemeCommand { get; }

    /// <summary>The error banner's "Try again" (after "Can't reach the server") signs in again.</summary>
    public AsyncRelayCommand RetryCommand => SignInCommand;

    public string UserName
    {
        get => _userName;
        set
        {
            if (SetProperty(ref _userName, value))
                SignInCommand.RaiseCanExecuteChanged();
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
                SignInCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>A message from before this page, for example "Session expired. Please sign in again."</summary>
    public string? Notice
    {
        get => _notice;
        private set
        {
            if (SetProperty(ref _notice, value))
                OnPropertyChanged(nameof(HasNotice));
        }
    }

    public bool HasNotice => !string.IsNullOrWhiteSpace(Notice);

    public string ThemeButtonText => _theme.IsDark ? "Light theme" : "Dark theme";

    public string DataSource => _data.SourceDescription;

    protected override void OnBusyChanged() => SignInCommand.RaiseCanExecuteChanged();

    private bool CanSignIn() => !IsBusy && !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    private async Task SignInAsync()
    {
        Notice = null;
        UserSession? user = null;

        await RunAsync(
            async () => user = await _data.SignInAsync(UserName.Trim(), Password),
            error =>
            {
                // On this page a 401 means wrong credentials, not an ended session.
                if (error.Kind != DataErrorKind.Unauthorized)
                    return false;
                ErrorMessage = "Wrong user name or password.";
                return true;
            });

        if (user is null)
            return;

        Password = "";
        Session.Start(user);
    }

    private void ToggleTheme()
    {
        _theme.Toggle();
        OnPropertyChanged(nameof(ThemeButtonText));
    }
}
