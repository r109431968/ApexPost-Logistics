using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>Sign-in page. The button is enabled only when both fields have text (CanExecute).</summary>
public sealed partial class SignInViewModel : ViewModelBase
{
    private const string SessionExpiredMessage = "Session expired. Please sign in again.";

    private readonly IShipmentDataService _data;
    private readonly ThemeService _theme;
    private readonly AppSettings _settings;

    public SignInViewModel(IShipmentDataService data, AppSession session, ThemeService theme, AppSettings settings)
        : base(session)
    {
        _data = data;
        _theme = theme;
        _settings = settings;
        UserName = "";
        Password = "";
        ApiAddressOverride = settings.ApiAddressOverride;
        Notice = session.LastEndReason == SessionEndReason.Expired ? SessionExpiredMessage : null;
    }

    /// <summary>
    /// The API address for a real phone (Week 9). It must be reachable before sign-in, so it is here as well as in Settings;
    /// it is saved at once and used from the next sign-in.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ServerAddress), nameof(SourceText))]
    public partial string ApiAddressOverride { get; set; }

    partial void OnApiAddressOverrideChanged(string value) => _settings.ApiAddressOverride = value;

    public string ServerAddress => ApiEndpoint.Resolve(ApiAddressOverride).ToString();

    /// <summary>True when the app talks to the API (false in the sample-data phone build).</summary>
    public bool UsesApi => _data is ApiShipmentDataService;

    /// <summary>The line under the sign-in form: the API address, or that the data is sample data on the device.</summary>
    public string SourceText => UsesApi ? $"Server: {ServerAddress}" : _data.SourceDescription;

    [ObservableProperty]
    public partial bool ShowServer { get; set; }

    // Two-way bound to the Entries. Every change re-checks whether Sign in may run.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Password { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? Notice { get; private set; }

    public bool HasNotice => !string.IsNullOrWhiteSpace(Notice);

    public string ThemeButtonText => _theme.IsDark ? "Light theme" : "Dark theme";

    public string DataSource => _data.SourceDescription;

    public override IAsyncRelayCommand RetryCommand => SignInCommand;

    private bool CanSignIn() => !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    // AllowConcurrentExecutions = false: while the request runs the command is disabled, so a double tap signs in once.
    [RelayCommand(CanExecute = nameof(CanSignIn), AllowConcurrentExecutions = false)]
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
        OnPropertyChanged(nameof(DataSource));
        Session.Start(user);
    }

    [RelayCommand]
    private void ToggleServer() => ShowServer = !ShowServer;

    [RelayCommand]
    private void ToggleTheme()
    {
        _theme.Toggle();
        OnPropertyChanged(nameof(ThemeButtonText));
    }
}
